using AgentFrameworkSamples.Workflows.Models;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace AgentFrameworkSamples.Agents;

public sealed class RouterAgent : AIAgent
{
    private readonly Func<AIAgent> _factory;
    private readonly string _name;

    public RouterAgent(string name, Func<AIAgent> factory)
    {
        _name = name;
        _factory = factory;
    }

    public override string? Name => _name;

    // Session handling is delegated to a throwaway inner agent
    protected override ValueTask<AgentSession> CreateSessionCoreAsync(CancellationToken ct = default)
        => _factory().CreateSessionAsync(ct);

    protected override ValueTask<JsonElement> SerializeSessionCoreAsync(
        AgentSession session, JsonSerializerOptions? options = null, CancellationToken ct = default)
        => _factory().SerializeSessionAsync(session, options, ct);

    protected override ValueTask<AgentSession> DeserializeSessionCoreAsync(
        JsonElement state, JsonSerializerOptions? options = null, CancellationToken ct = default)
        => _factory().DeserializeSessionAsync(state, options, ct);

    protected override Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages, AgentSession? session = null,
        AgentRunOptions? options = null, CancellationToken ct = default)
        => _factory().RunAsync(messages, session, options, ct);

    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages, AgentSession? session = null,
        AgentRunOptions? options = null, [EnumeratorCancellation] CancellationToken ct = default)
    {
        var inner = _factory(); // fresh Workflow + executors for this request
        var normalized = messages.Select(NormalizeToolResults).ToList();
        await foreach (var update in inner.RunStreamingAsync(normalized, session, options, ct))
            yield return update;
    }

    private static ChatMessage NormalizeToolResults(ChatMessage message)
    {
        if (message.Role != ChatRole.Tool)
            return message;

        var contents = message.Contents
            .Select(c => c is FunctionResultContent { Result: string json } frc
                ? new FunctionResultContent(
                    frc.CallId,
                    JsonSerializer.Deserialize<ApprovalResponse>(json, JsonSerializerOptions.Web))
                : c)
            .ToList();

        return new ChatMessage(message.Role, contents) { MessageId = message.MessageId };
    }
}