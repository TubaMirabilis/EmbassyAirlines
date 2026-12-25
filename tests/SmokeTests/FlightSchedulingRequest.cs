using NodaTime;
using Shared.Contracts;

namespace SmokeTests;

public sealed record FlightSchedulingRequest
{
    public required AirportDto DepartureAirport { get; init; }
    public required AirportDto ArrivalAirport { get; init; }
    public required AircraftDto Aircraft { get; init; }
    public required Duration FlightDuration { get; init; }
    public required string FlightNumberIata { get; init; }
    public required string FlightNumberIcao { get; init; }
}
