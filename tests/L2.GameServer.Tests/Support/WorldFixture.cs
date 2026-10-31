using L2.GameServer.World;

namespace L2.GameServer.Tests.Support;

/// <summary>A world with a manual clock, for tests that do not need the timing of the real scheduler.</summary>
internal sealed class WorldFixture
{
    private static int _lastObjectId = 0x10000000;

    private WorldFixture(WorldRegistry registry, ManualScheduler scheduler)
    {
        Registry = registry;
        Scheduler = scheduler;
    }

    public WorldRegistry Registry { get; }

    public ManualScheduler Scheduler { get; }

    /// <summary>The reference's turn-on and turn-off delays (1 s and 90 s) unless the test asks for other values.</summary>
    public static WorldConfig DefaultConfig { get; } = new(
        GridsAlwaysOn: false,
        NeighborTurnOnTime: TimeSpan.FromSeconds(1),
        NeighborTurnOffTime: TimeSpan.FromSeconds(90));

    public static WorldFixture Create(WorldConfig? config = null)
    {
        var scheduler = new ManualScheduler();
        var grid = new WorldRegionGrid(scheduler, config ?? DefaultConfig);
        return new WorldFixture(new WorldRegistry(grid), scheduler);
    }

    /// <summary>A fresh object id. Ids are unique for the whole test run, so a world never sees a collision between tests.</summary>
    public static int NextObjectId() => Interlocked.Increment(ref _lastObjectId);
}
