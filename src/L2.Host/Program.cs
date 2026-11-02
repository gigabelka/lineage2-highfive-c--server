using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using L2.Commons.Config;
using L2.Commons.Database;
using L2.Commons.Ids;
using L2.Commons.Scheduling;
using L2.Commons.Util;
using L2.GameServer;
using L2.GameServer.Administration;
using L2.GameServer.Clients;
using L2.GameServer.Hosting;
using L2.GameServer.Rl;
using L2.Host;
using L2.Host.Bootstrap;
using L2.LoginServer;

const int ExitUsage = 2;

StartupOptions options;
try
{
    options = StartupOptions.Parse(args);
}
catch (UsageException exception)
{
    Console.Error.WriteLine(exception.Message);
    return ExitUsage;
}

if (options.ShowHelp)
{
    Console.WriteLine(StartupOptions.Usage);
    return 0;
}

// Configuration is read before the file logger exists, so it logs to the console first.
using (var early = new LoggerConfiguration().WriteTo.Console(formatProvider: CultureInfo.InvariantCulture).CreateLogger())
using (var earlyFactory = LoggerFactory.Create(logging => logging.AddSerilog(early)))
{
    var config = ServerConfig.Load(options.ConfigDirectory, options.Role, earlyFactory.CreateLogger("Configuration"));
    return await RunAsync(args, options, config);
}

static async Task<int> RunAsync(string[] args, StartupOptions options, ServerConfig config)
{
    var builder = Host.CreateApplicationBuilder(args);
    builder.Logging.ClearProviders();
    builder.Logging.AddSerilog(CreateLogger(config.Logging), dispose: true);

    var sizes = config.Threads.Resolve(Environment.ProcessorCount);
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton(config);
    builder.Services.AddSingleton(config.Database);
    builder.Services.AddSingleton(config.Ids);
    builder.Services.AddSingleton<IScheduler>(services => new ThreadedScheduler(
        sizes,
        services.GetRequiredService<TimeProvider>(),
        services.GetRequiredService<ILogger<ThreadedScheduler>>()));
    builder.Services.AddSingleton<IDbConnectionFactory, MySqlDbConnectionFactory>();
    builder.Services.AddSingleton<DatabaseIdCleanup>();
    // The bootstrap fills the object-id allocator in; the game half reads it through the same instance.
    var state = new ServerState();
    builder.Services.AddSingleton(state);
    builder.Services.AddHostedService<ServerBootstrap>();

    // The hosted services start in the order they are registered: the database check first, then the halves. The login half's
    // link listener starts before the game half's link client connects to it.
    if (config.Login is not null)
    {
        builder.Services.AddLoginServer(config.Login);
    }

    if (config.GameWorld is not null && config.GameDatapack is not null && config.GameItems is not null && config.GameCombat is not null && config.GameSkills is not null && config.GameParty is not null
        && config.GameZones is not null && config.GameSandbox is not null && config.GameAi is not null)
    {
        builder.Services.AddGameWorld(
            config.GameWorld,
            config.DatapackRoot,
            config.GameDatapack,
            config.GameItems,
            config.GameCombat,
            config.GameSkills,
            config.GameParty,
            config.GameZones,
            config.GameSandbox,
            config.GameAi,
            () => state.ObjectIds);

        // The administration reads the two XML files of the configuration tree and the pages of the datapack; it registers before the client
        // side, which dispatches the commands of a client through it.
        builder.Services.AddAdministration(options.ConfigDirectory, config.DatapackRoot, config.Logging.Directory);
    }

    if (config.GameLink is not null)
    {
        builder.Services.AddGameServerLink(config.GameLink);
    }

    // The client listener is registered last: it is bound only when the world and the link have started.
    if (config.GameClient is not null && config.GameCreation is not null && config.GameSandbox is not null && config.GameDatapack is not null
        && config.GameFlood is not null && config.GameSecondaryAuth is not null && config.GamePacketDebug is not null && config.GameEnchant is not null)
    {
        builder.Services.AddGameClients(
            config.GameClient,
            config.GameNetwork,
            config.GameCreation,
            config.GameSandbox,
            () => state.ObjectIds,
            config.GameFlood,
            config.GameSecondaryAuth,
            config.GamePacketDebug,
            config.GameEnchant,
            config.GameSkillLearn);
    }

    // The bridge is registered last of all: it needs the world and the clients' character store, it starts after them, and it stops first, while the
    // database is still up. A failure to bind it is logged and does not stop the server.
    if (config.GameBridge is not null && config.GameWorld is not null && config.GameClient is not null && config.GameCreation is not null && config.GameDatapack is not null)
    {
        builder.Services.AddRlBridge(config.GameBridge, () => state.ObjectIds);
    }

    // The ordered stop is registered last, so it runs first: the bridge is stopped before the clients are disconnected and saved, while the scheduler
    // and the database are still up. The services that own those two steps stop again later in the sequence and find nothing to do.
    builder.Services.AddSingleton<IHostedService>(provider =>
    {
        var phases = new List<ShutdownPhase>();
        if (provider.GetService<RlBridgeServer>() is { } bridge)
        {
            phases.Add(new ShutdownPhase("bridge", bridge.StopAsync));
        }

        if (provider.GetService<GameClientHost>() is { } clients)
        {
            phases.Add(new ShutdownPhase("clients (disconnect and save)", clients.StopAsync));
        }

        return new ShutdownCoordinator(phases, provider.GetRequiredService<ILogger<ShutdownCoordinator>>());
    });

    // The report starts after everything else is up and has nothing to stop.
    builder.Services.AddSingleton<IHostedService, StartupReport>();

    using var host = builder.Build();
    var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
    var logger = host.Services.GetRequiredService<ILogger<ServerBootstrap>>();
    logger.LogInformation("L2.Host {Version} starting; configuration directory '{Directory}'.", typeof(Program).Assembly.GetName().Version, options.ConfigDirectory);

    // A configured seed makes the world's random draws repeatable, which the M11 parity comparisons use.
    if (config.GameRandomSeed != 0)
    {
        Rnd.Seed(config.GameRandomSeed);
        logger.LogInformation("The world's random generator is seeded with {Seed}.", config.GameRandomSeed);
    }

    await host.StartAsync();

    // --run-seconds stops the host after a fixed time; without it the host runs until Ctrl+C.
    using var limit = new CancellationTokenSource(options.RunFor ?? Timeout.InfiniteTimeSpan);
    using var registration = limit.Token.Register(lifetime.StopApplication);

    await host.WaitForShutdownAsync();
    Rnd.ResetSeed();
    return Environment.ExitCode;
}

static Serilog.ILogger CreateLogger(LogSettings settings)
{
    Directory.CreateDirectory(settings.Directory);
    return new LoggerConfiguration()
        .MinimumLevel.Is(settings.Level)
        .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
        .WriteTo.File(
            Path.Combine(settings.Directory, "l2-.log"),
            formatProvider: CultureInfo.InvariantCulture,
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14)
        .CreateLogger();
}
