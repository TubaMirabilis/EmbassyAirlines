using Shared.Abstractions;

namespace Shared.Contracts;

public sealed record EngineRemovedFromAircraftEvent(Guid Id, Guid EngineId, Guid AircraftId, string Position, DateTimeOffset RemovedAt) : IDomainEvent;
