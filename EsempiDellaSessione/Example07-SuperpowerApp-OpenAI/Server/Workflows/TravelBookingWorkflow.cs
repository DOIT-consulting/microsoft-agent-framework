using MafDemo.Workflows.Executors;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using System.Diagnostics;
using Workflows.Models.AgentCommands;
using Workflows.Models.HumanInTheLoopRequests;

namespace MafDemo.Workflows;

public static class TravelBookingWorkflow
{
    public static Workflow Create(
        IConfiguration configuration,
        IChatClient chatClient,
        IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator)
    {
        TravelBookingCoordinator travelBookingCoordinator = new(chatClient);
        DestinationFinder destinationFinder = new(chatClient, embeddingGenerator, configuration);
        RequestPort<ApproveTripSuggestionRequest, ApproveTripSuggestionResponse> approveTripSuggestion = RequestPort.Create<ApproveTripSuggestionRequest, ApproveTripSuggestionResponse>(id: nameof(ApproveTripSuggestionRequest));
        RequestPort<ConfirmCheckoutRequest, ConfirmCheckoutResponse> confirmCheckout = RequestPort.Create<ConfirmCheckoutRequest, ConfirmCheckoutResponse>(id: nameof(ConfirmCheckoutRequest));
        FlightAndHotelFinder flightAndHotelFinder1 = new(chatClient, configuration, 1);
        FlightAndHotelFinder flightAndHotelFinder2 = new(chatClient, configuration, 2);
        FlightAndHotelFinder flightAndHotelFinder3 = new(chatClient, configuration, 3);

        ReservationFulfiller reservationFulfiller = new(chatClient);

        ChatForwardingExecutor chatForwardingExecutor = new("ChatForwardingExecutor");

        ActivitySource workflowSource = new("MafDemo");
        Workflow workflow = new WorkflowBuilder(chatForwardingExecutor)
            .AddEdge<List<ChatMessage>>(chatForwardingExecutor, travelBookingCoordinator, null)
            .AddEdge<FindDestinationsCommand>(travelBookingCoordinator, destinationFinder, null)
            .AddEdge<FindDestinationsResult>(destinationFinder, travelBookingCoordinator, null)
            .AddFanOutEdge<FindFlightAndHotelCommand>(
                travelBookingCoordinator,
                targets: [flightAndHotelFinder1, flightAndHotelFinder2, flightAndHotelFinder3],
                targetSelector: (msg, count) => msg is null ? [] : [msg.Index % count])
            .AddEdge<FindFlightAndHotelResult>(flightAndHotelFinder1, travelBookingCoordinator, null)
            .AddEdge<FindFlightAndHotelResult>(flightAndHotelFinder2, travelBookingCoordinator, null)
            .AddEdge<FindFlightAndHotelResult>(flightAndHotelFinder3, travelBookingCoordinator, null)
            .AddEdge<ApproveTripSuggestionRequest>(travelBookingCoordinator, approveTripSuggestion, null)
            .AddEdge<ApproveTripSuggestionResponse>(approveTripSuggestion, travelBookingCoordinator, null)
            .AddEdge<FulfillReservationCommand>(travelBookingCoordinator, reservationFulfiller, null)
            .AddEdge<ConfirmCheckoutRequest>(reservationFulfiller, confirmCheckout, null)
            .AddEdge<ConfirmCheckoutResponse>(confirmCheckout, reservationFulfiller, null)
            .AddEdge<FulfillReservationResult>(reservationFulfiller, travelBookingCoordinator, null)
            .WithOutputFrom(travelBookingCoordinator)
            .WithOpenTelemetry(activitySource: workflowSource)
            .Build();

        // When you need to visualize the workflow...
        // string mermaid = workflow.ToMermaidString();
        // string graphViz = workflow.ToDotString();

        return workflow;
    }
}
