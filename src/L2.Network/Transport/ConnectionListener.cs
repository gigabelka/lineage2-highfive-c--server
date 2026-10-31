// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/network/ConnectionManager.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using L2.Network.Config;

namespace L2.Network.Transport;

/// <summary>
/// Accepts TCP connections on one endpoint and creates a <typeparamref name="TClient"/> for each one. The listener keeps the
/// clients that are open, so that <see cref="StopAsync"/> can disconnect them.
/// </summary>
public sealed class ConnectionListener<TClient> where TClient : Client<TClient>
{
    private readonly IPEndPoint _endPoint;
    private readonly Func<Socket, TClient> _clientFactory;
    private readonly NetworkConfig _config;
    private readonly PacketExecutor _executor;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<TClient, byte> _clients = new();
    private Socket? _listener;

    /// <param name="endPoint">The address to listen on. Port 0 asks the system for a free port; <see cref="LocalEndPoint"/> reports it.</param>
    /// <param name="clientFactory">Creates the protocol client for an accepted socket.</param>
    public ConnectionListener(IPEndPoint endPoint, Func<Socket, TClient> clientFactory, NetworkConfig config, PacketExecutor executor, ILogger logger)
    {
        _endPoint = endPoint;
        _clientFactory = clientFactory;
        _config = config;
        _executor = executor;
        _logger = logger;
    }

    /// <summary>The address the listener is bound to. Valid after <see cref="Start"/>.</summary>
    /// <exception cref="InvalidOperationException">The listener has not been started.</exception>
    public IPEndPoint LocalEndPoint =>
        _listener?.LocalEndPoint as IPEndPoint ?? throw new InvalidOperationException("The listener has not been started.");

    /// <summary>The number of connections that are open now.</summary>
    public int ConnectionCount => _clients.Count;

    /// <summary>The packet executor the clients of this listener use.</summary>
    public PacketExecutor Executor => _executor;

    /// <summary>Binds the socket and starts accepting. Runs until <see cref="StopAsync"/>.</summary>
    public void Start()
    {
        var listener = new Socket(_endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            listener.Bind(_endPoint);
            listener.Listen(_config.ListenBacklog);
        }
        catch
        {
            listener.Dispose();
            throw;
        }

        _listener = listener;
        Task.Run(() => AcceptLoopAsync(listener));
        _logger.LogInformation("Listening on {EndPoint}.", LocalEndPoint);
    }

    /// <summary>
    /// Stops accepting, disconnects every open client and waits for them to close, for at most the configured shutdown wait time.
    /// </summary>
    public async Task StopAsync()
    {
        _listener?.Dispose();

        var clients = _clients.Keys.ToArray();
        foreach (var client in clients)
        {
            client.Disconnect();
        }

        try
        {
            await Task.WhenAll(clients.Select(client => client.Closed)).WaitAsync(_config.ShutdownWaitTime);
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("{Count} connections were still open after the shutdown wait of {Wait}.", _clients.Count, _config.ShutdownWaitTime);
        }
    }

    /// <summary>Accepts until the listening socket is disposed by <see cref="StopAsync"/>.</summary>
    private async Task AcceptLoopAsync(Socket listener)
    {
        while (true)
        {
            Socket accepted;
            try
            {
                accepted = await listener.AcceptAsync();
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException exception) when (exception.SocketErrorCode == SocketError.OperationAborted)
            {
                // Windows reports a socket closed under a pending accept this way, not as ObjectDisposedException.
                return;
            }
            catch (SocketException exception)
            {
                _logger.LogWarning(exception, "Accepting a connection failed.");
                continue;
            }

            accepted.NoDelay = true;
            var client = _clientFactory(accepted);
            _clients[client] = 0;
            client.Start(disconnected => _clients.TryRemove(disconnected, out _));
        }
    }
}
