#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/LoginServerThread.java (the reconnect loop) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net.Sockets;
using L2.Network.Link;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Link;

/// <summary>
/// Keeps the link to the login half up. It connects, runs the handshake, and when the link ends it waits and tries again. The wait
/// starts at <see cref="GameLinkConfig.RetryMin"/> and doubles up to <see cref="GameLinkConfig.RetryMax"/>; a successful
/// registration resets it. The host starts this service without waiting for the login half, so a login half that is down or
/// starts later does not delay the game half.
/// </summary>
public sealed class GameLinkHost(
    GameLinkConfig config,
    ILoggerFactory loggerFactory,
    ILogger<GameLinkHost> logger) : IHostedService, ILoginLink, IDisposable
{
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(5);
    private readonly CancellationTokenSource _cancellation = new();
    private HexIdentity _identity = HexIdFile.Load(config.HexIdPath) ?? new HexIdentity(HexIdFile.Create(), null);
    private volatile LoginLinkSession? _session;
    private Task? _loop;

    public event Action<string, bool>? PlayerAuthResponded;

    public event Action<string>? KickRequested;

    public bool IsConnected => _session?.IsAuthenticated ?? false;

    public int ServerId => _session?.AssignedServerId ?? _identity.ServerId ?? config.RequestServerId;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _loop = Task.Run(() => RunAsync(_cancellation.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _cancellation.CancelAsync();
        if (_loop is null)
        {
            return;
        }

        try
        {
            await _loop.WaitAsync(StopWait, CancellationToken.None);
        }
        catch (TimeoutException)
        {
            logger.LogWarning("The login link did not stop within {Wait}.", StopWait);
        }
    }

    public bool SendPlayerInGame(IReadOnlyList<string> accounts) => _session?.Send(GameLinkPacketWriter.PlayerInGame(accounts)) ?? false;

    public bool SendPlayerLogout(string account) => _session?.Send(GameLinkPacketWriter.PlayerLogout(account)) ?? false;

    public bool SendPlayerAuthRequest(string account, int playOk1, int playOk2, int loginOk1, int loginOk2) =>
        _session?.Send(GameLinkPacketWriter.PlayerAuthRequest(account, playOk1, playOk2, loginOk1, loginOk2)) ?? false;

    public bool SendServerStatus(IReadOnlyList<(int Type, int Value)> attributes) =>
        _session?.Send(GameLinkPacketWriter.ServerStatus(attributes)) ?? false;

    public bool SendTempBan(string account, string address, long untilMilliseconds) =>
        _session?.Send(GameLinkPacketWriter.TempBan(account, address, untilMilliseconds)) ?? false;

    public void Dispose() => _cancellation.Dispose();

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var delay = config.RetryMin;
        while (!cancellationToken.IsCancellationRequested)
        {
            if (await ConnectOnceAsync(cancellationToken))
            {
                delay = config.RetryMin;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            logger.LogInformation("Connecting to the login server again in {Delay}.", delay);
            try
            {
                await Task.Delay(delay, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, config.RetryMax.Ticks));
        }
    }

    /// <summary>One attempt. Returns whether the registration was accepted during it.</summary>
    private async Task<bool> ConnectOnceAsync(CancellationToken cancellationToken)
    {
        using var tcp = new TcpClient { NoDelay = true };
        var session = (LoginLinkSession?)null;
        try
        {
            await tcp.ConnectAsync(config.LoginHost, config.LinkPort, cancellationToken);
            logger.LogInformation("Connected to the login server at {Host}:{Port}.", config.LoginHost, config.LinkPort);

            session = new LoginLinkSession(
                tcp.GetStream(),
                config,
                _identity.HexId,
                _identity.ServerId ?? config.RequestServerId,
                loggerFactory.CreateLogger<LoginLinkSession>(),
                (account, accepted) => PlayerAuthResponded?.Invoke(account, accepted),
                account => KickRequested?.Invoke(account));
            _session = session;
            return await session.RunAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is SocketException or IOException or ObjectDisposedException)
        {
            logger.LogWarning("The login server is not reachable: {Message}", exception.Message);
            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            _session = null;
            if (session?.AssignedServerId is { } assigned)
            {
                // A later connection asks for the id that was assigned, so it does not register as another server.
                _identity = _identity with { ServerId = assigned };
            }
        }
    }
}
