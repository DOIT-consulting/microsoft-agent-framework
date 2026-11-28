using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Workflows.Models.AgentCommands;
using Workflows.Models.HumanInTheLoopRequests;
using Workflows.Models.WorkflowOutputs;

namespace MafDemo.Workflows.Executors;

[SendsMessage(typeof(FindDestinationsCommand))]
[SendsMessage(typeof(ApproveTripSuggestionRequest))]
[SendsMessage(typeof(FulfillReservationCommand))]
[SendsMessage(typeof(FindFlightAndHotelCommand))]
[YieldsOutput(typeof(DataContent))]
internal partial class TravelBookingCoordinator : Executor
{
    private const string DestinationResultsKey = "destination-results";
    private const string FlightAndHotelResultsKey = "flight-and-hotel-results";
    private const string ApprovedFlightAndHotelResultKey = "approved-trip-suggestion";

    public TravelBookingCoordinator(IChatClient chatClient)
        : base(nameof(TravelBookingCoordinator))
    {
    }

    [MessageHandler]
    internal async ValueTask<FindDestinationsCommand> HandleAsync(
        List<ChatMessage> input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        return new FindDestinationsCommand(input.First().Text);
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
        ApproveTripSuggestionResponse input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        List<FindFlightAndHotelResult>? tripSuggestions = await ctx.ReadStateAsync<List<FindFlightAndHotelResult>>(FlightAndHotelResultsKey);
        FindFlightAndHotelResult? selectedSuggestion = tripSuggestions is null || tripSuggestions.Count <= input.TripSuggestionIndex ? null : tripSuggestions[(int)input.TripSuggestionIndex];

        if (selectedSuggestion is null)
        {
            await CompleteWithFailureAsync(ctx, "Selezione non valida o operazione annullata.");
            return;
        }

        await ctx.QueueStateUpdateAsync(ApprovedFlightAndHotelResultKey, selectedSuggestion, cancellationToken);
        await ctx.SendMessageAsync(new FulfillReservationCommand(selectedSuggestion));
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
        FindFlightAndHotelResult input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        List<FindDestinationsResult>? destinationSuggestions = await ctx.ReadStateAsync<List<FindDestinationsResult>>(DestinationResultsKey);
        if (destinationSuggestions is null || destinationSuggestions.Count == 0)
        {
            await CompleteWithFailureAsync(ctx, "Could not find destinationSuggestions");
            return;
        }

        List<FindFlightAndHotelResult>? tripSuggestions = await ctx.ReadStateAsync<List<FindFlightAndHotelResult>>(FlightAndHotelResultsKey);
        if (tripSuggestions is null)
        {
            tripSuggestions = new List<FindFlightAndHotelResult>();
        }

        tripSuggestions.Add(input);
        await ctx.QueueStateUpdateAsync(FlightAndHotelResultsKey, tripSuggestions, cancellationToken);

        if (tripSuggestions.Count == destinationSuggestions.Count)
        {
            FindFlightAndHotelResult[] nonEmptyTripSuggestions = tripSuggestions
                    .OfType<FindFlightAndHotelResult>()
                    .Where(f => !f.IsEmpty())
                    .OrderBy(t => t.DepartureDate)
                    .ToArray();

            if (nonEmptyTripSuggestions.Length > 0)
            {
                await ctx.QueueStateUpdateAsync(FlightAndHotelResultsKey, nonEmptyTripSuggestions, cancellationToken);
                await ctx.SendMessageAsync(new ApproveTripSuggestionRequest(nonEmptyTripSuggestions));
            }
            else
            {
                await CompleteWithFailureAsync(ctx, "Non ho trovato combinazioni di volo e hotel disponibili per la richiesta.");
            }
        }
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
        List<FindDestinationsResult?> input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        if (input.Count == 0)
        {
            await CompleteWithFailureAsync(ctx, "Non ho trovato risultati corrispondenti alla tua richiesta.");
            return;
        }
        else if (input.Count < 3)
        {
            await CompleteWithFailureAsync(ctx, "Si è verificato un problema nel fornire i suggerimenti di viaggio.");
        }

        await ctx.QueueStateUpdateAsync(DestinationResultsKey, input);
        for (int i = 0; i < input.Count; i++)
        {
            FindDestinationsResult? result = input[i];
            await ctx.SendMessageAsync(new FindFlightAndHotelCommand(i, result), cancellationToken);
        }
    }

    [MessageHandler]
    internal async ValueTask HandleAsync(
        FulfillReservationResult input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        FindFlightAndHotelResult? approved = await ctx.ReadStateAsync<FindFlightAndHotelResult>(ApprovedFlightAndHotelResultKey);
        if (approved is not null && input.Confirmed)
        {
            SuccessfulCompletionOutput successfulCompletionOutput = new(approved.DestinationLocation, input.Pnr, input.TransactionId);
            await ctx.YieldOutputAsync(successfulCompletionOutput.ToDataContent());
        }
        else
        {
            await CompleteWithFailureAsync(ctx, "La transazione è stata annullata.");
        }
    }

    private async Task CompleteWithFailureAsync(IWorkflowContext ctx, string error)
    {
        FailedCompletionOutput failedCompletionOutput = new(error);
        await ctx.YieldOutputAsync(failedCompletionOutput.ToDataContent());
    }
}