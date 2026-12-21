using Airports.Core.Models;
using Shared.Contracts;

namespace Airports.Api.Lambda;

internal static class AirportQueryExtensions
{
    public static IQueryable<AirportDto> SelectDto(this IQueryable<Airport> query) => query.Select(a => new AirportDto(
        a.Id,
        a.Name,
        a.IcaoCode,
        a.IataCode,
        a.TimeZoneId));
}
