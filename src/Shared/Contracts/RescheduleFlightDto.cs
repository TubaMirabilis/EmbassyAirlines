namespace Shared.Contracts;

public sealed record RescheduleFlightDto
{
    public required DateTime DepartureLocalTime { get; init; }
    public required DateTime ArrivalLocalTime { get; init; }
    public required string SchedulingAmbiguityPolicy { get; init; }
}
