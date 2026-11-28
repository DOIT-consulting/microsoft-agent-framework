namespace Workflows.Models.AgentCommands;

public record FindFlightAndHotelResult(
    string DepartureLocation,
    string DestinationLocation,
    string DestinationCountry,
    DateTimeOffset DepartureDate,
    DateTimeOffset ArrivalDate,
    DateTimeOffset CheckoutDate,
    string AirlineCompany,
    string FlightCode,
    string HotelName,
    string RoomName,
    Money TotalPrice)
{
    public static FindFlightAndHotelResult Empty(string destinationLocation = "--") =>
        new(
            DepartureLocation: string.Empty,
            DestinationLocation: destinationLocation,
            DestinationCountry: string.Empty,
            DepartureDate: DateTimeOffset.MinValue,
            ArrivalDate: DateTimeOffset.MinValue,
            CheckoutDate: DateTimeOffset.MinValue,
            AirlineCompany: string.Empty,
            FlightCode: string.Empty,
            HotelName: string.Empty,
            RoomName: string.Empty,
            TotalPrice: Money.Zero);

    public bool IsEmpty() =>
        string.IsNullOrWhiteSpace(DestinationLocation) ||
        string.IsNullOrWhiteSpace(AirlineCompany) ||
        string.IsNullOrWhiteSpace(FlightCode) ||
        string.IsNullOrWhiteSpace(HotelName);
}

public record Money(string Currency, decimal Amount)
{
    public static Money Zero =>
        new Money("EUR", 0m);
}