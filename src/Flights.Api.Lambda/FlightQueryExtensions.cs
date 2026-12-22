using Flights.Core.Models;
using Shared.Contracts;

namespace Flights.Api.Lambda;

internal static class FlightQueryExtensions
{
    public static IQueryable<FlightDto> SelectDto(
        this IQueryable<Flight> query) => query.Select(f => new FlightDto(
            f.Id,
            f.FlightNumberIata,
            f.FlightNumberIcao,
            f.DepartureAirport.Id,
            f.DepartureAirport.IataCode,
            f.DepartureAirport.IcaoCode,
            f.DepartureAirport.Name,
            f.DepartureAirport.TimeZoneId,
            f.ArrivalAirport.Id,
            f.ArrivalAirport.IataCode,
            f.Status.ToString(),
            f.ArrivalAirport.IcaoCode,
            f.ArrivalAirport.Name,
            f.ArrivalAirport.TimeZoneId,
            f.DepartureZonedTime.ToDateTimeOffset(),
            f.ArrivalZonedTime.ToDateTimeOffset(),
            f.ArrivalInstant.Minus(f.DepartureInstant).ToTimeSpan(),
            f.EconomyPrice.Amount,
            f.BusinessPrice.Amount,
            f.Aircraft.Id,
            f.Aircraft.EquipmentCode,
            f.Aircraft.TailNumber,
            f.SchedulingAmbiguityPolicy.ToString()
        ));
}
