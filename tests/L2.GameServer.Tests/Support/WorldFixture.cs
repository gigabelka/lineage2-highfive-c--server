using L2.Commons.Config;
using L2.GameServer.AI;
using L2.GameServer.Combat;
using L2.GameServer.Data;
using L2.GameServer.Effects;
using L2.GameServer.Groups;
using L2.GameServer.Items;
using L2.GameServer.Movement;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.World;
using L2.GameServer.Zones;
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

    public static WorldFixture Create(WorldConfig? config = null, CombatTables? combat = null, SkillSettings? skills = null, PartySettings? parties = null, SkillTable? skillTable = null, ZoneManager? zones = null, AiSettings? ai = null, NpcTemplates? npcs = null, ItemTemplates? items = null, CategoryData? categories = null, ItemSettings? itemSettings = null)
    {
        var scheduler = new ManualScheduler();
        var time = new FakeTimeProvider(LocalMidnight());
        var clock = new GameTimeTaskManager(scheduler, time, NullLogger<GameTimeTaskManager>.Instance);
        var movement = new MovementTaskManager(scheduler, NullLogger<MovementTaskManager>.Instance);
        var effects = new EffectTaskManager(scheduler, clock, NullLogger<EffectTaskManager>.Instance);
        var casts = new SkillCastTaskManager(scheduler, clock, NullLogger<SkillCastTaskManager>.Instance);
        var zoneTasks = new ZoneTaskManager(scheduler, clock, NullLogger<ZoneTaskManager>.Instance);
        var attackableTasks = new AttackableTaskManager(scheduler, clock, NullLogger<AttackableTaskManager>.Instance);
        var groundItems = new GroundItemTaskManager(scheduler, clock, NullLogger<GroundItemTaskManager>.Instance);
        var hits = new HitTaskManager(scheduler, NullLogger<HitTaskManager>.Instance);
        var grid = new WorldRegionGrid(scheduler, config ?? DefaultConfig);
        var settings = skills ?? TestSkills.Default;
        var table = skillTable ?? new SkillTable(static (_, _) => null, settings, new DatapackEffectFactory());
        var registry = new WorldRegistry(
            grid,
            clock,
            movement,
            combat ?? TestCombat.Shared,
            settings,
            parties ?? TestParties.Default,
            effects,
            casts,
            table,
            zones ?? ZoneManager.Empty,
            zoneTasks,
            ai ?? AiSettings.From(IniConfigReader.Parse(string.Empty)),
            attackableTasks,
            hits,
            groundItems,
            npcs ?? NpcTemplates.Empty,
            new ObjectIdSource(NextObjectId),
            categories,
            items,
            itemSettings);
        return new WorldFixture(registry, scheduler, time);
    }

    /// <summary>
    /// Runs the world for a number of seconds: ten game ticks each second, and the monsters' thinking once at the end of each second, as the think task runs
    /// once a second in the reference.
    /// </summary>
    public void RunSeconds(int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            for (var tick = 0; tick < GameTimeTaskManager.TicksPerSecond; tick++)
            {
                Step();
            }

            Registry.AttackableTasks.Tick();
            Registry.GroundItems.Tick();
        }
    }

    /// <summary>
    /// Advances one game tick: the fake clock by 100 ms, the in-game clock, then every moving creature, every effect list, every cast that is due, every
    /// hit that is due and every zone that has periodic work. The reference runs the clock, the movement, the effects, the casts and the zones on their own
    /// schedules; a test runs them in a fixed order.
    /// </summary>
    public void Step()
    {
        Time.Advance(TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick));
        Registry.Clock.Tick();
        Registry.Movement.Tick();
        Registry.Effects.Tick();
        Registry.Casts.Tick();
        Registry.Hits.Tick();
        Registry.ZoneTasks.Tick();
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
