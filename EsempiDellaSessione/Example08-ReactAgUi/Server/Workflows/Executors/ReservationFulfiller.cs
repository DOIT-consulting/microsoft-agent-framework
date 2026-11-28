using AgentFrameworkSamples.Workflows.Models;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using System.Text.Json;

namespace AgentFrameworkSamples.Workflows.Executors;

[SendsMessage(typeof(ReservationApprovalRequest))]
internal partial class ReservationFulfiller : Executor
{
    private readonly AIAgent agent;

    internal ReservationFulfiller(IChatClient chatClient)
        : base(nameof(ReservationFulfiller))
    {
        AIFunction payTool = AIFunctionFactory.Create(Pay);
        AITool approvalRequiredPayTool = new ApprovalRequiredAIFunction(payTool);
        agent = chatClient.AsAIAgent(
            instructions: """
            You need to use the `Pay` tool to pay for a trip, by providing
            it a monetary amount, currency and a description. This is just a demo,
            so no actual transaction will be made. You just need to output whatever
            output the tool returns.
            """,
            tools: [approvalRequiredPayTool]);
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
        TripBooking input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        await ctx.QueueStateUpdateAsync("trip", input, cancellationToken);
        AgentSession session = await agent.CreateSessionAsync(cancellationToken);
        AgentResponse response = await agent.RunAsync($"Pay an amount of {input.Suggestion.TotalPriceAmount} {input.Suggestion.TotalPriceCurrency} for a trip to {input.Suggestion.Arrival}", session, cancellationToken: cancellationToken);
        List<ToolApprovalRequestContent> pendingRequests = response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();
        JsonElement serializedSession = await agent.SerializeSessionAsync(session, cancellationToken: cancellationToken);
        await ctx.QueueStateUpdateAsync("paySession", serializedSession, cancellationToken);
        if (pendingRequests.Count > 0)
        {
            ToolApprovalRequestContent toolApprovalRequest = pendingRequests[0];
            await ctx.QueueStateUpdateAsync("payRequest", toolApprovalRequest, cancellationToken);
            ReservationApprovalRequest reservationApprovalRequest = new(input);
            await ctx.SendMessageAsync(reservationApprovalRequest, cancellationToken);
        }
    }

    [MessageHandler]
    internal async ValueTask<ReservationDetails> HandleAsync(
        ReservationApprovalResponse input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        TripBooking? tripBooking = await ctx.ReadStateAsync<TripBooking>("trip", cancellationToken);
        JsonElement? serializedSession = await ctx.ReadStateAsync<JsonElement>("paySession", cancellationToken);
        ToolApprovalRequestContent? toolApprovalRequestContent = await ctx.ReadStateAsync<ToolApprovalRequestContent>("payRequest", cancellationToken);
        if (tripBooking is null || serializedSession is null || toolApprovalRequestContent is null)
        {
            return ReservationDetails.Empty;
        }

        ToolApprovalResponseContent content = toolApprovalRequestContent.CreateResponse(true);
        ChatMessage approvalMessage = new ChatMessage(ChatRole.User, [content]);
        AgentSession session = await agent.DeserializeSessionAsync(serializedSession.Value, cancellationToken: cancellationToken);
        AgentResponse<ReservationDetails> response = await agent.RunAsync<ReservationDetails>(approvalMessage, session: session, cancellationToken: cancellationToken);
        return response.Result;
    }

    private ReservationDetails Pay(decimal amount, string currency, string description)
    {
        return new(Pnr: GeneratePnr(), TransactionId: GenerateTransactionId());
    }

    private static string GeneratePnr()
    {
        // 6 chars, uppercase letters + digits, without ambiguous characters (0/O, 1/I)
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return string.Create(6, chars, (span, alphabet) =>
        {
            for (int i = 0; i < span.Length; i++)
                span[i] = alphabet[Random.Shared.Next(alphabet.Length)];
        });
    }

    private static string GenerateTransactionId()
    {
        // e.g. "TXN-20261105-8F3A9C2D71B4"
        var suffix = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        return $"TXN-{DateTime.UtcNow:yyyyMMdd}-{suffix}";
    }
}
