using L2.GameServer.Actors;
using L2.GameServer.Administration;
using L2.GameServer.Data;
using L2.GameServer.Handlers;
using L2.GameServer.Sandbox;
using L2.GameServer.Skills.Targets;
using L2.GameServer.World;
using Microsoft.Extensions.Logging.Abstractions;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// The administration over a test world: the real access data and configuration, the real handler classes, and a dispatcher a test can run a command through.
/// The world is the same <see cref="WorldFixture"/> the other tests use; the NPC templates and the sandbox configuration can be given.
/// </summary>
internal sealed class AdminFixture : IDisposable
{
    private AdminFixture(
        WorldFixture world,
        GameData data,
        AdminData adminData,
        SandboxConfig sandbox,
        NpcTemplates npcs,
        AdminHtml html,
        FakeHostLifetime lifetime,
        GameShutdown shutdown,
        HandlerRegistries registries,
        AdminCommandHandler dispatcher,
        SandboxSpawner spawner)
    {
        World = world;
        Data = data;
        AdminData = adminData;
        Sandbox = sandbox;
        Npcs = npcs;
        Html = html;
        Lifetime = lifetime;
        Shutdown = shutdown;
        Registries = registries;
        Dispatcher = dispatcher;
        Spawner = spawner;
    }

    public WorldFixture World { get; }

    public GameData Data { get; }

    public AdminData AdminData { get; }

    public SandboxConfig Sandbox { get; }

    public NpcTemplates Npcs { get; }

    public AdminHtml Html { get; }

    public FakeHostLifetime Lifetime { get; }

    public GameShutdown Shutdown { get; }

    public HandlerRegistries Registries { get; }

    public AdminCommandHandler Dispatcher { get; }

    public SandboxSpawner Spawner { get; }

    public static AdminFixture Create(NpcTemplates? npcs = null, SandboxConfig? sandbox = null)
    {
        var world = WorldFixture.Create();
        var data = TestDatapack.Shared;
        var adminData = AdminData.Load(RepositoryPaths.ConfigDirectory, NullLogger<AdminData>.Instance);
        sandbox ??= new SandboxConfig(new Location(82512, 148649, -3495));
        npcs ??= NpcTemplates.Empty;
        var html = new AdminHtml(Path.Combine(RepositoryPaths.DatapackRoot, "data", "html", "admin"));
        var lifetime = new FakeHostLifetime();
        var shutdown = new GameShutdown(lifetime, TimeProvider.System, NullLogger<GameShutdown>.Instance);
        var spawner = new SandboxSpawner(world.Registry, npcs, WorldFixture.NextObjectId);

        IAdminCommandHandler[] handlers =
        [
            new AdminAdmin(html),
            new AdminHelp(adminData, html),
            new AdminHtmlCommand(html),
            new AdminSpawn(spawner, npcs, sandbox),
            new AdminTeleport(world.Registry),
            new AdminGoto(world.Registry),
            new AdminRecall(world.Registry),
            new AdminKill(world.Registry),
            new AdminHeal(world.Registry),
            new AdminRes(world.Registry),
            new AdminInvul(),
            new AdminLevel(data),
            new AdminCreateItem(data, html),
            new AdminEnchant(html),
            new AdminTarget(world.Registry),
            new AdminGm(adminData, NullLogger<AdminGm>.Instance),
            new AdminShutdown(shutdown, NullLogger<AdminShutdown>.Instance),
            new AdminReload(adminData, NullLogger<AdminReload>.Instance),
        ];

        var registries = HandlerRegistries.CreateEmpty();
        registries.Admin.RegisterAll(handlers);
        registries.Target.RegisterAll(TargetHandlers.Table.Values);
        var dispatcher = new AdminCommandHandler(adminData, registries, NullLogger<AdminCommandHandler>.Instance);
        return new AdminFixture(world, data, adminData, sandbox, npcs, html, lifetime, shutdown, registries, dispatcher, spawner);
    }

    /// <summary>A character of the sandbox point with the given access level, its notifier attached, and an inventory that can make items.</summary>
    public (Player Player, RecordingNotifier Notifier) Player(string name = "Admin", int accessLevel = 100)
    {
        var player = new Player(
            World.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), name, account: "account", accessLevel: accessLevel),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new L2.GameServer.Items.PlayerInventory([], WorldFixture.NextObjectId));
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;
        player.SpawnMe(82512, 148649, -3495);
        return (player, notifier);
    }

    /// <summary>Runs a command line as the character, as a client's packet would.</summary>
    public bool Run(Player player, string command) => Dispatcher.OnCommand(player, command);

    public void Dispose() => Lifetime.Dispose();
}
