#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/GameServer.java (the client listener, bound last in the start-up) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Config;
using L2.Network.Transport;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>
/// Accepts the game clients. It is the last section of the game half's start-up, as in the reference: the listener is bound only once the world and
/// the link to the login half are started. A failure to bind, or a configuration this build cannot run, stops the host with exit code 1.
/// </summary>
public sealed class GameClientHost(
    GameClientConfig config,
    NetworkConfig network,
    GameClientServices services,
    ILoggerFactory loggerFactory,
    IHostApplicationLifetime lifetime,
    ILogger<GameClientHost> logger) : IHostedService, IDisposable
{
    private PacketExecutor? _executor;
    private ConnectionListener<GameClient>? _listener;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (config.PacketEncryption)
            {
                throw new InvalidOperationException("PacketEncryption = True is not supported by this build; set it to False in GameServer.ini.");
            }

            _executor = new PacketExecutor(network.ResolveThreadPoolSize(Environment.ProcessorCount), network.ThreadPriority, loggerFactory.CreateLogger("GamePackets"));
            var executor = _executor;
            _listener = new ConnectionListener<GameClient>(
                config.EndPoint,
                socket => new GameClient(socket, network, executor, loggerFactory.CreateLogger<GameClient>(), services),
                network,
                executor,
                loggerFactory.CreateLogger<ConnectionListener<GameClient>>());
            _listener.Start();
            logger.LogInformation(
                "Game server accepts clients on {EndPoint}; protocol revisions {Revisions}.",
                _listener.LocalEndPoint,
                string.Join(", ", config.ProtocolRevisions));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogCritical(exception, "The game server failed to start its client listener; the host is stopping.");
            Environment.ExitCode = 1;
            lifetime.StopApplication();
        }

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_listener is not null)
        {
            await _listener.StopAsync();
        }

        logger.LogInformation("Game client listener stopped.");
    }

    /// <remarks>
    /// The host is registered as a singleton and as a hosted service, so the container may dispose it twice. The executor is released once; a second
    /// call finds it gone and does nothing, because <see cref="PacketExecutor.Dispose"/> cannot run twice.
    /// </remarks>
    public void Dispose()
    {
        var executor = Interlocked.Exchange(ref _executor, null);
        executor?.Dispose();
    }
}
