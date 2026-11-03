using System.Net;
using System.Threading;
using L2.Commons.Config;
using L2.Commons.Ids;
using L2.Commons.Scheduling;
using L2.GameServer.Administration;
using L2.GameServer.AI;
using L2.GameServer.Characters;
using L2.GameServer.Clients;
using L2.GameServer.Combat;
using L2.GameServer.Data;
using L2.GameServer.Effects;
using L2.GameServer.Groups;
using L2.GameServer.Handlers;
using L2.GameServer.Items;
using L2.GameServer.Items.Handlers;
using L2.GameServer.Movement;
using L2.GameServer.Sandbox;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.World;
using L2.GameServer.Zones;
using L2.Network.Config;
using L2.Network.Transport;
using Microsoft.Extensions.Logging.Abstractions;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// The client side of the game half assembled without the host: the client listener, the table of accounts, the ignored-packet log and the world
/// the characters enter, over <see cref="FakeLoginLink"/>. The listener binds to a free loopback port, so tests can run side by side.
/// </summary>
internal sealed class GameStack : IAsyncDisposable
{
    private readonly PacketExecutor _executor;
    private readonly ConnectionListener<GameClient> _listener;
    private readonly ThreadedScheduler _scheduler;

    private GameStack(PacketExecutor executor, ConnectionListener<GameClient> listener, FakeLoginLink link, ThreadedScheduler scheduler, WorldRegistry world)
    {
        _executor = executor;
        _listener = listener;
        _scheduler = scheduler;
        Link = link;
        World = world;
    }

    public FakeLoginLink Link { get; }

    /// <summary>The world the characters enter. A test finds a player that entered by its object id.</summary>
    public WorldRegistry World { get; }

    public IPEndPoint ClientEndPoint => _listener.LocalEndPoint;

    /// <summary>
    /// Starts the client side with the revisions the shipped file allows and the given id from the link. The creation rules are the shipped
    /// <c>Custom/</c> values, and the new characters get object ids from 100000 on.
    /// </summary>
    public static GameStack Start(int serverId = 2, ICharacterStore? characters = null, int deleteAfterDays = 1, AdminCommandHandler? admin = null)
    {
        var link = new FakeLoginLink(serverId);
        var config = new GameClientConfig(
            new IPEndPoint(IPAddress.Loopback, 0),
            [267, 268, 271, 273],
            PacketEncryption: false,
            MaxCharactersPerAccount: 7,
            DeleteCharAfterDays: deleteAfterDays);
        var network = new NetworkConfig(
            ShutdownWaitTime: TimeSpan.FromSeconds(2),
            ThreadPriority: ThreadPriority.Normal,
            DropPackets: false,
            DropPacketThreshold: 2500,
            ThreadPoolSize: 2,
            PacketBacklog: 256,
            ListenBacklog: 100);

        var store = characters ?? new FakeCharacterStore();
        var data = GameData.Load(DatapackFixture.Root);
        var scheduler = new ThreadedScheduler(new ThreadPoolSizes(2, 2, 2), TimeProvider.System, NullLogger<ThreadedScheduler>.Instance);
        var clock = new GameTimeTaskManager(scheduler, TimeProvider.System, NullLogger<GameTimeTaskManager>.Instance);
        var movement = new MovementTaskManager(scheduler, NullLogger<MovementTaskManager>.Instance);
        var grid = new WorldRegionGrid(scheduler, new WorldConfig(GridsAlwaysOn: false, NeighborTurnOnTime: TimeSpan.FromSeconds(1), NeighborTurnOffTime: TimeSpan.FromSeconds(90)));
        var combat = CombatTables.From(data, CombatRules.From(IniConfigReader.Parse(string.Empty), IniConfigReader.Parse(string.Empty), IniConfigReader.Parse(string.Empty)), ClassBalance.Neutral);
        var effects = new EffectTaskManager(scheduler, clock, NullLogger<EffectTaskManager>.Instance);
        var casts = new SkillCastTaskManager(scheduler, clock, NullLogger<SkillCastTaskManager>.Instance);
        var zoneTasks = new ZoneTaskManager(scheduler, clock, NullLogger<ZoneTaskManager>.Instance);
        var ids = new IdAllocator(new IdManagerConfig(false, 100_000, 200_000, 1_000, 0.8, 1.5), []);
        var world = new WorldRegistry(
            grid,
            clock,
            movement,
            combat,
            SkillSettings.From(IniConfigReader.Parse(string.Empty)),
            PartySettings.From(IniConfigReader.Parse(string.Empty), IniConfigReader.Parse(string.Empty)),
            effects,
            casts,
            new SkillTable(
                (id, level) => data.Registries.Skills.Find(id, level),
                SkillSettings.From(IniConfigReader.Parse(string.Empty)),
                new DatapackEffectFactory(),
                data.Registries.Skills.IsEnchantable),
            ZoneManager.Empty,
            zoneTasks,
            AiSettings.From(IniConfigReader.Parse(string.Empty)),
            new AttackableTaskManager(scheduler, clock, NullLogger<AttackableTaskManager>.Instance),
            new HitTaskManager(scheduler, NullLogger<HitTaskManager>.Instance),
            new GroundItemTaskManager(scheduler, clock, NullLogger<GroundItemTaskManager>.Instance),
            data.Registries.Npcs,
            new ObjectIdSource(() => ids.GetNextId()));
        var sandbox = new SandboxConfig(new Location(82512, 148649, -3495));
        var creation = new CharacterCreation(
            store,
            config.MaxCharactersPerAccount,
            new CharacterCreationConfig(
                NameTemplate: ".*",
                ForbiddenNames: ["annou", "ammou", "amnou", "anmou", "anou", "amou"],
                AllowedRaces: new HashSet<Race> { Race.Human, Race.Elf, Race.DarkElf, Race.Orc, Race.Dwarf },
                StartingVitalityPoints: 20_000,
                StartingTitle: string.Empty),
            data,
            sandbox,
            TimeProvider.System,
            () => ids,
            NullLogger<CharacterCreation>.Instance);

        var executor = new PacketExecutor(2, ThreadPriority.Normal, NullLogger.Instance);
        var handlers = HandlerRegistries.CreateEmpty();
        handlers.Item.RegisterAll(
        [
            new EnchantScrolls(),
            new Shots(),
            new ItemSkills(),
            new ExtractableItems(NullLogger<ExtractableItems>.Instance),
            new EnchantAttributeHandler(),
            new Calculator(),
            new RollingDice(),
        ]);
        var services = new GameClientServices(
            config,
            link,
            new GameAuthentication(link),
            new IgnoredPacketLog(NullLogger<IgnoredPacketLog>.Instance),
            new CharacterList(store, TimeProvider.System, deleteAfterDays),
            creation,
            new CharacterLoader(store, data, world, () => ids.GetNextId()),
            sandbox,
            data,
            TimeProvider.System,
            () => 600,
            Admin: admin,
            Handlers: handlers,
            Enchant: EnchantSettings.Shipped);
        var listener = new ConnectionListener<GameClient>(
            config.EndPoint,
            socket => new GameClient(socket, network, executor, NullLogger.Instance, services),
            network,
            executor,
            NullLogger.Instance);
        listener.Start();

        return new GameStack(executor, listener, link, scheduler, world);
    }

    public async ValueTask DisposeAsync()
    {
        await _listener.StopAsync();
        _executor.Dispose();
        _scheduler.Dispose();
    }
}
