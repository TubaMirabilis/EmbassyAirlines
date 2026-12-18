using Aircraft.Core.Models;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts;

namespace Aircraft.Api.Lambda;

internal static class AircraftQueryExtensions
{
    public static IQueryable<AircraftDto> SelectDto(this IQueryable<Core.Models.Aircraft> query) => query.Select(a => new AircraftDto(
        a.Id,
        a.TailNumber,
        a.EquipmentCode,
        a.DryOperatingWeight.Kilograms,
        a.MaximumTakeoffWeight.Kilograms,
        a.MaximumLandingWeight.Kilograms,
        a.MaximumZeroFuelWeight.Kilograms,
        a.MaximumFuelWeight.Kilograms,
        new AircraftSituationDto(a.Situation.Status.ToString(),
        a.Situation.Status == Status.Parked ? a.Situation.ParkedAt! : a.Situation.EnRouteTo!),
        a.Seats.Count,
        a.InitialBlockTime,
        a.InitialBlockTime + (EF.Functions.Sum(a.CompletedFlights.Select(f => f.Milestones.OnBlockAt - f.Milestones.OffBlockAt)) ?? TimeSpan.Zero)
        ));
}
