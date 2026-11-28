using Workflows.Models.AgentCommands;

namespace Workflows.Models.HumanInTheLoopRequests;

public record ApproveTripSuggestionRequest(FindFlightAndHotelResult[] Suggestions);