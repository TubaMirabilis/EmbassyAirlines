namespace Shared.Contracts;

public sealed record CompletedFlightDto(Guid Id, string DepartureAirportIcaoCode,
    string ArrivalAirportIcaoCode, DateTimeOffset OffBlockAt, DateTimeOffset TakeOffAt,
    DateTimeOffset LandingAt, DateTimeOffset OnBlockAt, TimeSpan BlockTime, TimeSpan AirTime);
