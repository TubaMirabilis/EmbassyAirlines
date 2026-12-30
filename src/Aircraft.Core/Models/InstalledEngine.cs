using Shared;

namespace Aircraft.Core.Models;

public sealed class InstalledEngine
{
    private InstalledEngine(Guid id, EnginePosition position, DateTimeOffset installedAt)
    {
        Ensure.NotEmpty(id);
        if (!Enum.IsDefined(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }
        Id = id;
        Position = position;
        InstalledAt = installedAt;
    }
    private InstalledEngine()
    {
    }
    public Guid Id { get; private set; }
    public EnginePosition Position { get; private set; }
    public DateTimeOffset InstalledAt { get; private set; }
    public static InstalledEngine Create(Guid id, EnginePosition position, DateTimeOffset installedAt) => new(id, position, installedAt);
}
