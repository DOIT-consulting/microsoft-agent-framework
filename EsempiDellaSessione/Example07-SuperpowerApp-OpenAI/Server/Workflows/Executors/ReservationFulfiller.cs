using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using System.Text.Json;
using Workflows.Models.AgentCommands;
using Workflows.Models.HumanInTheLoopRequests;

namespace MafDemo.Workflows.Executors;

[SendsMessage(typeof(ConfirmCheckoutRequest))]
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
        FulfillReservationCommand input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        await ctx.QueueStateUpdateAsync("trip", input, cancellationToken);
        AgentSession session = await agent.CreateSessionAsync(cancellationToken);
        AgentResponse response = await agent.RunAsync($"Pay an amount of {input.Suggestion.TotalPrice.Amount} {input.Suggestion.TotalPrice.Currency} for a trip to {input.Suggestion.DestinationLocation}", session, cancellationToken: cancellationToken);
        List<ToolApprovalRequestContent> pendingRequests = response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().ToList();
        JsonElement serializedSession = await agent.SerializeSessionAsync(session, cancellationToken: cancellationToken);
        await ctx.QueueStateUpdateAsync("paySession", serializedSession, cancellationToken);
        if (pendingRequests.Count > 0)
        {
            ToolApprovalRequestContent toolApprovalRequest = pendingRequests[0];
            await ctx.QueueStateUpdateAsync("payRequest", toolApprovalRequest, cancellationToken);
            ConfirmCheckoutRequest confirmCheckoutRequest = new(
                input.Suggestion.DestinationLocation,
                input.Suggestion.TotalPrice.Amount,
                input.Suggestion.TotalPrice.Currency);

            await ctx.SendMessageAsync(confirmCheckoutRequest, cancellationToken);
        }
    }

    [MessageHandler]
    internal async ValueTask<FulfillReservationResult> HandleAsync(
        ConfirmCheckoutResponse input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        FulfillReservationCommand? tripBooking = await ctx.ReadStateAsync<FulfillReservationCommand>("trip", cancellationToken);
        JsonElement? serializedSession = await ctx.ReadStateAsync<JsonElement>("paySession", cancellationToken);
        ToolApprovalRequestContent? toolApprovalRequestContent = await ctx.ReadStateAsync<ToolApprovalRequestContent>("payRequest", cancellationToken);
        if (tripBooking is null || serializedSession is null || toolApprovalRequestContent is null || !input.Confirmed)
        {
            return FulfillReservationResult.Empty;
        }

        ToolApprovalResponseContent content = toolApprovalRequestContent.CreateResponse(true);
        ChatMessage approvalMessage = new ChatMessage(ChatRole.User, [content]);
        AgentSession session = await agent.DeserializeSessionAsync(serializedSession.Value, cancellationToken: cancellationToken);
        AgentResponse<FulfillReservationResult> response = await agent.RunAsync<FulfillReservationResult>(approvalMessage, session: session, cancellationToken: cancellationToken);
        return response.Result;
    }

    private FulfillReservationResult Pay(decimal amount, string currency, string description) =>
        new(Confirmed: true, Pnr: GeneratePnr(), TransactionId: GenerateTransactionId());

    private static string GeneratePnr()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return string.Create(6, chars, (span, alphabet) =>
        {
            for (int i = 0; i < span.Length; i++)
                span[i] = alphabet[Random.Shared.Next(alphabet.Length)];
        });
    }

    private static string GenerateTransactionId()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        return $"TXN-{DateTime.UtcNow:yyyyMMdd}-{suffix}";
    }
}
