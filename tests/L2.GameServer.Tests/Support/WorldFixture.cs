using L2.GameServer.Movement;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.World;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// A world with a manual scheduler and a fake clock. The scheduler drives the region timers; <see cref="Step"/> advances the in-game
/// clock by one tick and runs the movement, so a test can walk a creature tick by tick.
/// </summary>
internal sealed class WorldFixture
{
    private static int _lastObjectId = 0x10000000;

    private WorldFixture(WorldRegistry registry, ManualScheduler scheduler, FakeTimeProvider time)
    {
        Registry = registry;
        Scheduler = scheduler;
        Time = time;
    }

    public WorldRegistry Registry { get; }

    public ManualScheduler Scheduler { get; }

    public FakeTimeProvider Time { get; }

    /// <summary>The reference's turn-on and turn-off delays (1 s and 90 s) unless the test asks for other values.</summary>
    public static WorldConfig DefaultConfig { get; } = new(
        GridsAlwaysOn: false,
        NeighborTurnOnTime: TimeSpan.FromSeconds(1),
        NeighborTurnOffTime: TimeSpan.FromSeconds(90));

    public static WorldFixture Create(WorldConfig? config = null, CombatTables? combat = null)
    {
        var scheduler = new ManualScheduler();
        var time = new FakeTimeProvider(LocalMidnight());
        var clock = new GameTimeTaskManager(scheduler, time, NullLogger<GameTimeTaskManager>.Instance);
        var movement = new MovementTaskManager(scheduler, NullLogger<MovementTaskManager>.Instance);
        var grid = new WorldRegionGrid(scheduler, config ?? DefaultConfig);
        return new WorldFixture(new WorldRegistry(grid, clock, movement, combat ?? TestCombat.Shared), scheduler, time);
    }

    /// <summary>
    /// Advances one game tick: the fake clock by 100 ms, the in-game clock, then every moving creature. The reference runs the clock and
    /// the movement on their own schedules; a test runs them in a fixed order.
    /// </summary>
    public void Step()
    {
        Time.Advance(TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick));
        Registry.Clock.Tick();
        Registry.Movement.Tick();
    }

    /// <summary>A fresh object id. Ids are unique for the whole test run, so a world never sees a collision between tests.</summary>
    public static int NextObjectId() => Interlocked.Increment(ref _lastObjectId);

    /// <summary>Local midnight of 1 January 2026, so that the in-game day starts at zero when the test starts.</summary>
    private static DateTimeOffset LocalMidnight()
    {
        var day = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(day, TimeZoneInfo.Local.GetUtcOffset(day));
    }
}
