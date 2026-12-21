using Airports.Core.Models;
using Shared.Contracts;

namespace Airports.Api.Lambda;

internal static class AirportExtensions
{
    public static AirportDto ToDto(this Airport airport) => new(airport.Id, airport.Name, airport.IcaoCode, airport.IataCode, airport.TimeZoneId);
}
