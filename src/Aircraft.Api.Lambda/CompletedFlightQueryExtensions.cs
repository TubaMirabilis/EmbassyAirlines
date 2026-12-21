using Aircraft.Core.Models;
using Shared.Contracts;

namespace Aircraft.Api.Lambda;

internal static class CompletedFlightQueryExtensions
{
    public static IQueryable<CompletedFlightDto> SelectDto(
        this IQueryable<CompletedFlight> query)
        => query.Select(f => new CompletedFlightDto(
            f.Id,
            f.DepartureAirportIcao,
            f.ArrivalAirportIcao,
            f.Milestones.OffBlockAt,
            f.Milestones.TakeOffAt,
            f.Milestones.LandingAt,
            f.Milestones.OnBlockAt,
            f.Milestones.OnBlockAt - f.Milestones.OffBlockAt,
            f.Milestones.LandingAt - f.Milestones.TakeOffAt
        ));
}
