using Aircraft.Core.Models;
using Shared.Contracts;

namespace Aircraft.Api.Lambda;

internal static class CompletedFlightExtensions
{
    public static CompletedFlightDto ToDto(this CompletedFlight flight) => new(
        flight.Id,
        flight.DepartureAirportIcao,
        flight.ArrivalAirportIcao,
        flight.Milestones.OffBlockAt,
        flight.Milestones.TakeOffAt,
        flight.Milestones.LandingAt,
        flight.Milestones.OnBlockAt,
        flight.BlockTime,
        flight.AirTime);
}
