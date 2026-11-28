namespace AgentFrameworkSamples.Workflows.Models;

public record TripSuggestion(
    string Departure,
    string Arrival,
    DateTimeOffset DepartureDate,
    DateTimeOffset ArrivalDate,
    string AirlineCompany,
    string FlightCode,
    string HotelName,
    string RoomName,
    decimal TotalPriceAmount,
    string TotalPriceCurrency);