namespace Workflows.Models.AgentCommands;

public record FindFlightAndHotelCommand(int Index, FindDestinationsResult? DestinationSuggestion);