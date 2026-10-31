// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/LoginServer.java (the game server listener) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using L2.LoginServer.Security;
using Microsoft.Extensions.Logging;

namespace L2.LoginServer.Link;

/// <summary>
/// Accepts game server connections on the link port. Each accepted connection runs its own <see cref="GameLinkSession"/>. An
/// address that the <see cref="ConnectionThrottle"/> refuses is closed at once.
/// </summary>
public sealed class GameLinkListener(
    IPEndPoint endPoint,
    ConnectionThrottle throttle,
    Func<Stream, GameLinkSession> sessionFactory,
    ILogger logger) : IDisposable
{
    private const int Backlog = 100;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly ConcurrentDictionary<Task, byte> _sessions = new();
    private Socket? _listener;

    /// <summary>The address the listener is bound to. Valid after <see cref="Start"/>.</summary>
    public IPEndPoint LocalEndPoint =>
        _listener?.LocalEndPoint as IPEndPoint ?? throw new InvalidOperationException("The listener has not been started.");

    /// <summary>Binds the socket and starts accepting. Runs until <see cref="StopAsync"/>.</summary>
    public void Start()
    {
        var listener = new Socket(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            listener.Bind(endPoint);
            listener.Listen(Backlog);
        }
        catch
        {
            listener.Dispose();
            throw;
        }

        _listener = listener;
        _ = Task.Run(() => AcceptLoopAsync(listener));
        logger.LogInformation("Listening for game servers on {EndPoint}.", LocalEndPoint);
    }

    /// <summary>Stops accepting and cancels the sessions. Waits for them to end for at most five seconds.</summary>
    public async Task StopAsync()
    {
        _cancellation.Cancel();
        _listener?.Dispose();
        try
        {
            await Task.WhenAll(_sessions.Keys).WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            logger.LogWarning("Game server links were still open after the shutdown wait.");
        }
    }

    /// <summary>Releases the cancellation source. Call it after <see cref="StopAsync"/>.</summary>
    public void Dispose() => _cancellation.Dispose();

    private async Task AcceptLoopAsync(Socket listener)
    {
        while (true)
        {
            Socket accepted;
            try
            {
                accepted = await listener.AcceptAsync(_cancellation.Token);
            }
            catch (Exception exception) when (exception is ObjectDisposedException or OperationCanceledException)
            {
                return;
            }
            catch (SocketException exception)
            {
                logger.LogWarning(exception, "Accepting a game server connection failed.");
                continue;
            }

            accepted.NoDelay = true;
            var address = (accepted.RemoteEndPoint as IPEndPoint)?.Address ?? IPAddress.None;
            if (!throttle.TryAccept(address))
            {
                logger.LogWarning("Refused a game server connection from {Address}: too many connections.", address);
                accepted.Dispose();
                continue;
            }

            var session = sessionFactory(new NetworkStream(accepted, ownsSocket: true));
            var running = session.RunAsync(_cancellation.Token);
            _sessions[running] = 0;
            _ = running.ContinueWith(
                task =>
                {
                    _sessions.TryRemove(task, out _);
                    throttle.Release(address);
                },
                TaskScheduler.Default);
        }
    }
}
