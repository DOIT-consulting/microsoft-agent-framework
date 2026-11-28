using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Workflows.Models.HumanInTheLoopRequests;

namespace MafDemo.Routing;

public sealed class RouterAgent : AIAgent
{
    private readonly IChatClient _classifier;
    private readonly IDictionary<AgenticRoute, Func<AIAgent>> _targets;

    public RouterAgent(
        IChatClient classifier,
        IDictionary<AgenticRoute, Func<AIAgent>> targets)
    {
        _classifier = classifier;
        // Factories are invoked per call on purpose: a Workflow built from shared
        // executor instances cannot be reused across runs, so each run gets a fresh one.
        // All conversation state lives in the (inner) session, not in the agent instance.
        _targets = targets;
    }

    public override string? Name => "RouterAgent";

    // ---------------------------------------------------------------- run

    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = messages.Select(NormalizeToolResults).ToList();
        var (agent, inner) = await ResolveAsync(normalized, session, cancellationToken);
        return await agent.RunAsync(normalized, inner, options, cancellationToken);
    }

    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var normalized = messages.Select(NormalizeToolResults).ToList();
        var (agent, inner) = await ResolveAsync(normalized, session, cancellationToken);

        await foreach (AgentResponseUpdate update in
            agent.RunStreamingAsync(normalized, inner, options, cancellationToken))
        {
            yield return update;
        }
    }

    // ------------------------------------------------- tool result fix-up

    // Human-in-the-loop replies often arrive as JSON strings (after going through a
    // UI/transport); the workflow needs the typed response object.
    private static ChatMessage NormalizeToolResults(ChatMessage message)
    {
        if (message.Role != ChatRole.Tool)
            return message;

        List<AIContent> contents = message.Contents
            .Select(content => content is FunctionResultContent { Result: string json } frc
                ? new FunctionResultContent(frc.CallId, ParseApprovalResponse(json))
                : content)
            .ToList();

        return new ChatMessage(message.Role, contents) { MessageId = message.MessageId };
    }

    private static BaseResponse ParseApprovalResponse(string json)
        => JsonSerializer.Deserialize<BaseResponse>(json.Trim(), JsonSerializerOptions.Web)
           ?? throw new InvalidOperationException("Could not deserialize response");

    protected override ValueTask<AgentSession> CreateSessionCoreAsync(CancellationToken cancellationToken = default)
        => new(new RouterSession());

    protected override async ValueTask<JsonElement> SerializeSessionCoreAsync(
        AgentSession session,
        JsonSerializerOptions? jsonSerializerOptions = null,
        CancellationToken cancellationToken = default)
    {
        var rs = (RouterSession)session;
        var inner = new Dictionary<AgenticRoute, JsonElement>();

        foreach (var (route, innerSession) in rs.Inner)
        {
            inner[route] = await _targets[route]()
                .SerializeSessionAsync(innerSession, jsonSerializerOptions, cancellationToken);
        }

        return JsonSerializer.SerializeToElement(
            new RouterSessionState(rs.Current, inner), jsonSerializerOptions);
    }

    protected override async ValueTask<AgentSession> DeserializeSessionCoreAsync(
        JsonElement serializedState,
        JsonSerializerOptions? jsonSerializerOptions = null,
        CancellationToken cancellationToken = default)
    {
        RouterSessionState state = serializedState.Deserialize<RouterSessionState>(jsonSerializerOptions);
        RouterSession rs = new() { Current = state?.Current };

        if (state?.Inner is not null)
        {
            foreach (var (route, element) in state.Inner)
            {
                rs.Inner[route] = await _targets[route]()
                    .DeserializeSessionAsync(element, jsonSerializerOptions, cancellationToken);
            }
        }

        return rs;
    }

    private sealed record RouterSessionState(
        AgenticRoute? Current,
        Dictionary<AgenticRoute, JsonElement>? Inner);


    private async Task<(AIAgent Agent, AgentSession Session)> ResolveAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session,
        CancellationToken ct)
    {
        var rs = session as RouterSession
            ?? throw new InvalidOperationException(
                "Create the session with the router agent (CreateSessionAsync) and pass it back on every call.");

        // Sticky routing: stay with the current target, unless there is none yet
        // or it was a rejection (give the user's next message a fresh chance).
        AgenticRoute route = rs.Current is { } current && current != AgenticRoute.Reject
            ? current
            : await ClassifyAsync(messages, ct);

        rs.Current = route;

        AIAgent agent = _targets[route]();

        if (!rs.Inner.TryGetValue(route, out AgentSession? inner))
        {
            inner = await agent.CreateSessionAsync(ct);
            rs.Inner[route] = inner;
        }

        return (agent, inner);
    }

    private async Task<AgenticRoute> ClassifyAsync(IEnumerable<ChatMessage> messages, CancellationToken ct)
    {
        return AgenticRoute.TravelBooking;

        // Only plain user/assistant text; tool calls and results are noise here.
        var context = messages
            .Where(m => (m.Role == ChatRole.User || m.Role == ChatRole.Assistant)
                        && !string.IsNullOrWhiteSpace(m.Text))
            .TakeLast(6)
            .Select(m => new ChatMessage(m.Role, m.Text));

        List<ChatMessage> prompt =
        [
            new(ChatRole.System, """
                Pick the best handler for the user's last message.
                Valid routes:
                - TravelBooking: the user wants suggestions or help for a trip. A destination
                  (even a very vague one) is specified and also a date or a date range of one month
                  at most. The user might not indicate the departure location or the year period.
                  Those informations can be inferred so they're not required. Assume 1 person if
                  the number of travellers is not specified.
                - Reject: anything else.
                Answer only with one of the valid routes.
                """){
            },
            .. context
        ];

        ChatResponse<AgenticRouteDecision> decision = await _classifier.GetResponseAsync<AgenticRouteDecision>(
            prompt,
            new ChatOptions { Temperature = 0 },
            cancellationToken: ct);

        return decision.TryGetResult(out AgenticRouteDecision? result)
            ? result.Route
            : AgenticRoute.Reject;
    }
}
