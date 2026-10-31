// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/LoginServer.java (the start-up order of the login server) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Crypto;
using L2.Commons.Scheduling;
using L2.LoginServer.Accounts;
using L2.LoginServer.Clients;
using L2.LoginServer.Config;
using L2.LoginServer.GameServers;
using L2.LoginServer.Link;
using L2.LoginServer.Login;
using L2.LoginServer.Security;
using L2.Network.Crypto;
using L2.Network.Transport;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.LoginServer;

/// <summary>
/// Starts the login half: the game server registry from the database, then the link listener, then the client listener, and last
/// the five-minute purge of stale login sessions. The order is the reference's. A failure stops the host with exit code 1, as the
/// database check does.
/// </summary>
public sealed class LoginServerHost(
    LoginServerSettings settings,
    LoginController controller,
    GameServerRegistry servers,
    IAccountStore accounts,
    IGameServerStore store,
    BannedIpList bans,
    ConnectionThrottle throttle,
    RsaKeyPool keys,
    SessionKeyPool sessionKeys,
    IScheduler scheduler,
    ILoggerFactory loggerFactory,
    IHostApplicationLifetime lifetime,
    ILogger<LoginServerHost> logger) : IHostedService, IDisposable
{
    private PacketExecutor? _executor;
    private GameLinkListener? _link;
    private ConnectionListener<LoginClient>? _clients;
    private IScheduledTask? _purge;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            var rows = await store.LoadAsync(cancellationToken);
            servers.Load(rows);
            logger.LogInformation("Loaded {Count} game servers from the database.", rows.Count);

            var network = settings.Network;
            _executor = new PacketExecutor(network.ResolveThreadPoolSize(Environment.ProcessorCount), network.ThreadPriority, loggerFactory.CreateLogger("Packets"));

            _link = new GameLinkListener(
                settings.Login.LinkEndPoint,
                throttle,
                stream => new GameLinkSession(
                    stream,
                    keys.Pick(),
                    settings.Login,
                    controller,
                    servers,
                    accounts,
                    store,
                    bans,
                    loggerFactory.CreateLogger<GameLinkSession>()),
                loggerFactory.CreateLogger<GameLinkListener>());
            _link.Start();

            var executor = _executor;
            _clients = new ConnectionListener<LoginClient>(
                settings.Login.ClientEndPoint,
                socket => new LoginClient(
                    socket,
                    network,
                    executor,
                    loggerFactory.CreateLogger<LoginClient>(),
                    controller,
                    keys,
                    sessionKeys),
                network,
                executor,
                loggerFactory.CreateLogger<ConnectionListener<LoginClient>>());
            _clients.Start();

            _purge = scheduler.ScheduleAtFixedRate(controller.PurgeStaleSessions, LoginController.LoginTimeout, LoginController.LoginTimeout);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogCritical(exception, "The login server failed to start; the host is stopping.");
            Environment.ExitCode = 1;
            lifetime.StopApplication();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _purge?.Cancel();
        if (_clients is not null)
        {
            await _clients.StopAsync();
        }

        if (_link is not null)
        {
            await _link.StopAsync();
            _link.Dispose();
        }

        logger.LogInformation("Login server stopped.");
    }

    public void Dispose() => _executor?.Dispose();
}

/// <summary>Everything the login half needs from the configuration tree, as the host reads it.</summary>
/// <param name="Login">The values of <c>LoginServer.ini</c> and the link port.</param>
/// <param name="Network">The <c>[Login]</c> section of <c>Network.ini</c>.</param>
/// <param name="ServerNamesPath">The <c>servername.xml</c> file.</param>
/// <param name="BannedIpPath">The <c>banned_ip.cfg</c> file.</param>
public sealed record LoginServerSettings(
    LoginServerConfig Login,
    L2.Network.Config.NetworkConfig Network,
    string ServerNamesPath,
    string BannedIpPath);
