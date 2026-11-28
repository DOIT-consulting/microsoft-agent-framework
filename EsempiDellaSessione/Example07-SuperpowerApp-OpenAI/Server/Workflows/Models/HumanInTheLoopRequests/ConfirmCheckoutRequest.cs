namespace Workflows.Models.HumanInTheLoopRequests;

public record ConfirmCheckoutRequest(
    string Destination,
    decimal TotalPriceAmount,
    string TotalPriceCurrency);
