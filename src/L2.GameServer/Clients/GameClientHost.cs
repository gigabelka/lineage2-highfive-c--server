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
    private int _stopped;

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

    /// <summary>The address the clients are accepted on, while the listener is up.</summary>
    public System.Net.IPEndPoint? LocalEndPoint => _listener?.LocalEndPoint;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var listener = Interlocked.Exchange(ref _listener, null);
        if (listener is not null)
        {
            await listener.StopAsync();
            logger.LogInformation("Game client listener stopped.");
        }

        // The coordinator stops this service first, and the hosted-service sequence stops it again; the report is written once.
        if (Interlocked.Exchange(ref _stopped, 1) == 0)
        {
            ReportIgnoredPackets();
        }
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

    /// <summary>
    /// Logs the client packets this run ignored, as the opcode review of M13 asks. The list holds what the clients actually sent, not every opcode a
    /// client could send; an empty list means no client session reached the server.
    /// </summary>
    private void ReportIgnoredPackets()
    {
        var ignored = services.Ignored.Snapshot();
        if (ignored.Count == 0)
        {
            logger.LogInformation("Opcode review: no client packet was ignored during this run.");
            return;
        }

        logger.LogInformation("Opcode review: {Count} client packets were ignored during this run.", ignored.Count);
        foreach (var (packet, reason) in ignored)
        {
            logger.LogInformation("Opcode review: {Packet} — {Reason}.", packet, reason);
        }
    }
}
