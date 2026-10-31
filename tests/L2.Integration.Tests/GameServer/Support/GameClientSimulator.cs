using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// A game client as the wire sees it, before encryption: each frame is a two-byte little-endian length that counts itself, then the payload. The
/// client shows whether the server closed the connection, and a receive that waits too long throws <see cref="TimeoutException"/>.
/// </summary>
internal sealed class GameClientSimulator : IAsyncDisposable
{
    private static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(5);
    private readonly TcpClient _tcp;

    private GameClientSimulator(TcpClient tcp) => _tcp = tcp;

    public static async Task<GameClientSimulator> ConnectAsync(IPEndPoint endPoint)
    {
        var tcp = new TcpClient { NoDelay = true };
        await tcp.ConnectAsync(endPoint.Address, endPoint.Port);
        return new GameClientSimulator(tcp);
    }

    public async Task SendAsync(byte[] payload)
    {
        var frame = new byte[payload.Length + 2];
        BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)frame.Length);
        payload.CopyTo(frame, 2);
        await _tcp.GetStream().WriteAsync(frame);
    }

    /// <summary>The next payload. Throws when the server closed the connection instead.</summary>
    public async Task<byte[]> ReceiveAsync(TimeSpan? timeout = null) =>
        await TryReceiveAsync(timeout) ?? throw new InvalidOperationException("The server closed the connection before it sent a packet.");

    /// <summary>The next payload, or null when the server closed the connection first.</summary>
    public async Task<byte[]?> TryReceiveAsync(TimeSpan? timeout = null)
    {
        using var cancel = new CancellationTokenSource(timeout ?? DefaultWait);
        var stream = _tcp.GetStream();
        try
        {
            var header = new byte[2];
            await stream.ReadExactlyAsync(header, cancel.Token);
            var payload = new byte[BinaryPrimitives.ReadUInt16LittleEndian(header) - 2];
            await stream.ReadExactlyAsync(payload, cancel.Token);
            return payload;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            throw new TimeoutException("No packet arrived in time.");
        }
        catch (Exception exception) when (exception is EndOfStreamException or IOException or SocketException)
        {
            return null;
        }
    }

    public ValueTask DisposeAsync()
    {
        _tcp.Dispose();
        return ValueTask.CompletedTask;
    }
}
