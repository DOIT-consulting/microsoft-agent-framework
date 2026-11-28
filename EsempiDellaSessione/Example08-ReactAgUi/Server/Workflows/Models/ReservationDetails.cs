namespace AgentFrameworkSamples.Workflows.Models;

public record ReservationDetails(string? Pnr, string? TransactionId)
{
    public static ReservationDetails Empty =>
        new(null, null);
}