using AgentFrameworkSamples.Workflows.Models;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace AgentFrameworkSamples.Workflows.Executors;

[SendsMessage(typeof(UserPrompt))]
[SendsMessage(typeof(TripApprovalRequest))]
[SendsMessage(typeof(TripBooking))]
[SendsMessage(typeof(OrderedDestinationSuggestion))]
[YieldsOutput(typeof(DataContent))]
internal partial class TravelBookingCoordinator : Executor
{
    public TravelBookingCoordinator(IChatClient chatClient)
        : base(nameof(TravelBookingCoordinator))
    {
    }

    [MessageHandler]
    internal async ValueTask<UserPrompt> HandleAsync(
        List<ChatMessage> input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        return new UserPrompt(input.First().Text);
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
        TripApprovalResponse input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        List<TripSuggestion>? tripSuggestions = await ctx.ReadStateAsync<List<TripSuggestion>>("tripSuggestions");
        TripSuggestion? selectedSuggestion = tripSuggestions is null || tripSuggestions.Count <= input.TripIndex ? null : tripSuggestions[(int)input.TripIndex];

        if (selectedSuggestion is null)
        {
            await CompleteWithNoResultFound(ctx);
            return;
        }

        await ctx.SendMessageAsync(new TripBooking(selectedSuggestion));
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
        TripSuggestion? input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        List<DestinationSuggestion>? destinationSuggestions = await ctx.ReadStateAsync<List<DestinationSuggestion>>("destinationSuggestions");
        List<TripSuggestion?>? tripSuggestions = await ctx.ReadStateAsync<List<TripSuggestion?>>("tripSuggestions");


        if (tripSuggestions is null)
        {
            tripSuggestions = new List<TripSuggestion?>();
        }

        tripSuggestions.Add(input);
        await ctx.QueueStateUpdateAsync("tripSuggestions", tripSuggestions, cancellationToken);

        if (destinationSuggestions?.Count == tripSuggestions.Count)
        {
            List<TripSuggestion> nonEmptyTripSuggestions = tripSuggestions.OfType<TripSuggestion>().Where(t => t.Departure is not null).ToList();
            await ctx.QueueStateUpdateAsync("tripSuggestions", nonEmptyTripSuggestions, cancellationToken);
            await ctx.SendMessageAsync(new TripApprovalRequest(nonEmptyTripSuggestions));
        }
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
    List<DestinationSuggestion> input,
    IWorkflowContext ctx,
    CancellationToken cancellationToken = default)
    {
        if (input.Count == 0)
        {
            await CompleteWithNoResultFound(ctx);
            return;
        }

        await ctx.QueueStateUpdateAsync("destinationSuggestions", input);
        for (int i = 0; i < input.Count; i++)
        {
            await ctx.SendMessageAsync(new OrderedDestinationSuggestion(i, input[i]), cancellationToken);
        }
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
        ReservationDetails input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        CompletionReport completionReport = new(input);
        await ctx.YieldOutputAsync(completionReport.ToDataContent());
    }

    private async Task CompleteWithNoResultFound(IWorkflowContext ctx)
    {
        // TODO: Use another event, such as AbortedOperation
        CompletionReport completionReport = new(null);
        await ctx.YieldOutputAsync(completionReport.ToDataContent());
    }
}