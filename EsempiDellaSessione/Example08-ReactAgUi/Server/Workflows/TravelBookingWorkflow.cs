using AgentFrameworkSamples.Workflows.Executors;
using AgentFrameworkSamples.Workflows.Models;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using System.Diagnostics;

namespace AgentFrameworkSamples.Workflows;

public static class TravelBookingWorkflow
{
    public static Workflow Create(
        IConfiguration configuration,
        IChatClient chatClient,
        IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator)
    {
        TravelBookingCoordinator travelBookingCoordinator = new(chatClient);
        DestinationAdvisor destinationAdvisor = new(chatClient, embeddingGenerator, configuration);
        RequestPort<TripApprovalRequest, TripApprovalResponse> tripApproval = RequestPort.Create<TripApprovalRequest, TripApprovalResponse>("ApproveTrip");
        RequestPort<ReservationApprovalRequest, ReservationApprovalResponse> reservationApproval = RequestPort.Create<ReservationApprovalRequest, ReservationApprovalResponse>("ApproveReservation");
        FlightAndHotelFinder flightAndHotelFinder1 = new(chatClient, configuration, 1);
        FlightAndHotelFinder flightAndHotelFinder2 = new(chatClient, configuration, 2);
        FlightAndHotelFinder flightAndHotelFinder3 = new(chatClient, configuration, 3);

        ReservationFulfiller reservationFulfiller = new(chatClient);

        ChatForwardingExecutor chatForwardingExecutor = new("ChatForwardingExecutor");

        ActivitySource workflowSource = new("Experimental.Microsoft.Extensions.AI");
        Workflow workflow = new WorkflowBuilder(chatForwardingExecutor)
            .AddEdge(chatForwardingExecutor, travelBookingCoordinator)
            .AddEdge(travelBookingCoordinator, destinationAdvisor)
            .AddEdge(destinationAdvisor, travelBookingCoordinator)
            .AddFanOutEdge<OrderedDestinationSuggestion>(
                travelBookingCoordinator,
                targets: [flightAndHotelFinder1, flightAndHotelFinder2, flightAndHotelFinder3],
                targetSelector: (msg, count) => msg is null ? [] : [msg.Index % count])
            .AddFanInBarrierEdge([flightAndHotelFinder1, flightAndHotelFinder2, flightAndHotelFinder3], travelBookingCoordinator)
            .AddEdge(travelBookingCoordinator, tripApproval)
            //.AddEdge(request, responseParser)
            //.AddEdge(responseParser, travelBookingCoordinator)
            .AddEdge(tripApproval, travelBookingCoordinator)
            .AddEdge(travelBookingCoordinator, reservationFulfiller)
            .AddEdge(reservationFulfiller, reservationApproval)
            .AddEdge(reservationApproval, reservationFulfiller)
            .AddEdge(reservationFulfiller, travelBookingCoordinator)
            .WithOutputFrom(travelBookingCoordinator)
            .WithOpenTelemetry(
                configure: a => a.EnableSensitiveData = true, // Set this to false in production
                activitySource: workflowSource)
            .Build();

        return workflow;
    }
}
