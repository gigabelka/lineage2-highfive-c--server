using System.Net;
using System.Net.Sockets;
using Grpc.Net.Client;
using L2.Commons.Config;
using L2.Commons.Ids;
using L2.Commons.Scheduling;
using L2.GameServer;
using L2.GameServer.AI;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Groups;
using L2.GameServer.Items;
using L2.GameServer.Rl;
using L2.GameServer.Sandbox;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.World;
using L2.GameServer.Zones;
using L2.Integration.Tests.GameServer.Support;
using L2Env.V1;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace L2.Integration.Tests.Bridge;

/// <summary>
/// The game world and the bridge, registered the way the host registers them, and served on a free loopback port that the generated client calls. The
/// characters are kept in the fake store, so the harness needs no database. The hosted services start in the order they are registered and stop in the
/// reverse order, as the host starts and stops them.
/// </summary>
internal sealed class BridgeHarness : IAsyncDisposable
{
    private readonly ServiceProvider _provider;
    private readonly ThreadedScheduler _scheduler;
    private readonly IHostedService[] _hosted;
    private readonly GrpcChannel _channel;

    private BridgeHarness(ServiceProvider provider, ThreadedScheduler scheduler, IHostedService[] hosted, GrpcChannel channel, FakeCharacterStore store)
    {
        _provider = provider;
        _scheduler = scheduler;
        _hosted = hosted;
        _channel = channel;
        Client = new L2Env.V1.L2Env.L2EnvClient(channel);
        World = provider.GetRequiredService<WorldRegistry>();
        Store = store;
        Loader = provider.GetRequiredService<CharacterLoader>();
    }

    /// <summary>The client of the bridge, which is the trainer's side of the contract.</summary>
    public L2Env.V1.L2Env.L2EnvClient Client { get; }

    /// <summary>The world the bridge's agents and monsters are in, for the checks that read it directly.</summary>
    public WorldRegistry World { get; }

    /// <summary>The character table the bridge saves to, for the checks of what a character keeps between its agent sessions.</summary>
    public FakeCharacterStore Store { get; }

    /// <summary>The loader that turns a character row into a player, for the checks of what a saved character brings back.</summary>
    public CharacterLoader Loader { get; }

    /// <summary>
    /// Starts the world and the bridge. The address and the port default to a free loopback port; a test can name others to check the refusals.
    /// </summary>
    public static async Task<BridgeHarness> StartAsync(string bindAddress = "127.0.0.1", int? port = null)
    {
        port ??= FreePort();
        var scheduler = new ThreadedScheduler(new ThreadPoolSizes(Scheduled: 4, Instant: 4, Priority: 2), TimeProvider.System, NullLogger<ThreadedScheduler>.Instance);
        var ini = IniConfigReader.Parse(string.Empty);
        var sandbox = new SandboxConfig(new Location(82512, 148649, -3495));
        var ids = new IdAllocator(new IdManagerConfig(false, 100_000, 200_000, 1_000, 0.8, 1.5), []);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IScheduler>(scheduler);
        services.AddGameWorld(
            new WorldConfig(GridsAlwaysOn: false, NeighborTurnOnTime: TimeSpan.FromSeconds(1), NeighborTurnOffTime: TimeSpan.FromSeconds(90)),
            L2.Integration.Tests.Support.RepositoryRoot.Value,
            DatapackOptions.From(ini),
            ItemSettings.From(ini),
            CombatSettings.From(ini, ini, ini, ini),
            SkillSettings.From(ini),
            PartySettings.From(ini, ini),
            ZoneSettings.From(ini),
            sandbox,
            AiSettings.From(ini),
            () => ids);

        // The character side, as the game's clients register it, over a store that keeps its rows in memory.
        var store = new FakeCharacterStore();
        services.AddSingleton<ICharacterStore>(store);
        services.AddSingleton(provider => new CharacterCreation(
            provider.GetRequiredService<ICharacterStore>(),
            0,
            new CharacterCreationConfig(
                NameTemplate: ".*",
                ForbiddenNames: [],
                AllowedRaces: new HashSet<Race> { Race.Human, Race.Elf, Race.DarkElf, Race.Orc, Race.Dwarf },
                StartingVitalityPoints: 20_000,
                StartingTitle: string.Empty),
            provider.GetRequiredService<GameData>(),
            sandbox,
            TimeProvider.System,
            () => ids,
            provider.GetRequiredService<ILogger<CharacterCreation>>()));
        services.AddSingleton(provider => new CharacterLoader(
            provider.GetRequiredService<ICharacterStore>(),
            provider.GetRequiredService<GameData>(),
            provider.GetRequiredService<WorldRegistry>(),
            () => ids.GetNextId()));

        services.AddRlBridge(
            new RlBridgeConfig(
                Enabled: true,
                BindAddress: bindAddress,
                Port: port.Value,
                ObservationRadius: 1500,
                MaxNeighbors: 32,
                DefaultTickMs: 100,
                AgentAccount: "rl_agents",
                HomeScatter: 150),
            () => ids);

        var provider = services.BuildServiceProvider();
        var hosted = provider.GetServices<IHostedService>().ToArray();
        foreach (var service in hosted)
        {
            await service.StartAsync(CancellationToken.None);
        }

        var channel = GrpcChannel.ForAddress($"http://127.0.0.1:{port}");
        return new BridgeHarness(provider, scheduler, hosted, channel, store);
    }

    public async ValueTask DisposeAsync()
    {
        for (var index = _hosted.Length - 1; index >= 0; index--)
        {
            await _hosted[index].StopAsync(CancellationToken.None);
        }

        _channel.Dispose();
        await _provider.DisposeAsync();
        _scheduler.Dispose();
    }

    /// <summary>A port that is free at the moment of the call. It is used by the harness only.</summary>
    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
