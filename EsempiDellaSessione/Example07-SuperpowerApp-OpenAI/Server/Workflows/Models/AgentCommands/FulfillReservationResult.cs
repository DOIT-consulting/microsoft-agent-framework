namespace Workflows.Models.AgentCommands;

public record FulfillReservationResult(bool Confirmed, string? Pnr, string? TransactionId)
{
    public static FulfillReservationResult Empty => new(false, null, null);
}