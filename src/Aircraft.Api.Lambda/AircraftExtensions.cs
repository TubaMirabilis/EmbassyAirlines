using Shared.Contracts;

namespace Aircraft.Api.Lambda;

internal static class AircraftExtensions
{
    public static AircraftDto ToDto(this Core.Models.Aircraft aircraft) => new(
        aircraft.Id,
        aircraft.TailNumber,
        aircraft.EquipmentCode,
        aircraft.DryOperatingWeight.Kilograms,
        aircraft.MaximumTakeoffWeight.Kilograms,
        aircraft.MaximumLandingWeight.Kilograms,
        aircraft.MaximumZeroFuelWeight.Kilograms,
        aircraft.MaximumFuelWeight.Kilograms,
        aircraft.Situation.ToDto(),
        aircraft.Seats.Count,
        aircraft.InitialBlockTime,
        aircraft.TotalBlockTime
    );
}
