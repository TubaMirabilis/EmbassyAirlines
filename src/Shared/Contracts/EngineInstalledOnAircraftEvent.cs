using Shared.Abstractions;

namespace Shared.Contracts;

public sealed record EngineInstalledOnAircraftEvent(Guid Id, Guid EngineId, Guid AircraftId, string Position, DateTimeOffset InstalledAt) : IDomainEvent;
