// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/network/Client.java, Connection.java, handler/ReadHandler.java and handler/WriteHandler.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Buffers;
using System.Buffers.Binary;
using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using L2.Network.Config;
using L2.Network.Crypto;
using L2.Network.Packets;

namespace L2.Network.Transport;

/// <summary>
/// One accepted connection with its read loop and its write loop. The protocol is implemented by a subclass: it creates the
/// packets for the opcodes it knows in <see cref="ParsePacket"/>, and it sends the first packet from <see cref="OnConnected"/>.
/// </summary>
/// <remarks>
/// The reference splits this into <c>Client</c> and <c>Connection</c>. Here they are one class, because the write loop and
/// the read loop share the cipher and the disconnect state.
/// </remarks>
public abstract class Client<TClient> where TClient : Client<TClient>
{
    private const int MaxFrameLength = ushort.MaxValue;

    private readonly Socket _socket;
    private readonly NetworkConfig _config;
    private readonly ILogger _logger;
    private readonly PacketMailbox<TClient> _mailbox;
    private readonly Channel<WritablePacket<TClient>> _outbound = Channel.CreateUnbounded<WritablePacket<TClient>>(new UnboundedChannelOptions { SingleReader = true });
    private readonly PacketWriter _writer = new();
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly IPEndPoint? _remoteEndPoint;
    private int _queued;
    private int _disconnected;
    private volatile bool _closing;
    private volatile IPacketCipher? _cipher;
    private Action<TClient>? _onDisconnected;

    protected Client(Socket socket, NetworkConfig config, PacketExecutor executor, ILogger logger)
    {
        _socket = socket;
        _config = config;
        _logger = logger;
        _mailbox = executor.CreateMailbox<TClient>(config.PacketBacklog);
        _remoteEndPoint = socket.RemoteEndPoint as IPEndPoint;
    }

    /// <summary>The address of the peer, or <c>null</c> when the platform does not report one.</summary>
    public IPEndPoint? RemoteEndPoint => _remoteEndPoint;

    /// <summary>Whether the connection is still open. A client is connected from accept until <see cref="Disconnect"/>.</summary>
    public bool IsConnected => Volatile.Read(ref _disconnected) == 0;

    /// <summary>Completes when the connection has been closed and its resources released.</summary>
    public Task Closed => _closed.Task;

    /// <summary>
    /// The cipher of this connection, or <c>null</c> for plain packets. The protocol sets it. Set it before the packet that
    /// the peer must read encrypted is queued; the read loop picks up the value on the next frame.
    /// </summary>
    public IPacketCipher? Cipher
    {
        get => _cipher;
        set => _cipher = value;
    }

    /// <summary>Queues a packet for sending. A packet that is dropped under back-pressure is discarded silently.</summary>
    public void WritePacket(WritablePacket<TClient> packet)
    {
        if (_closing || !IsConnected)
        {
            return;
        }

        OnPacketQueued(packet);

        if (_config.DropPackets && Volatile.Read(ref _queued) > _config.DropPacketThreshold && packet.CanBeDropped((TClient)this))
        {
            return;
        }

        Interlocked.Increment(ref _queued);
        if (!_outbound.Writer.TryWrite(packet))
        {
            Interlocked.Decrement(ref _queued);
        }
    }

    /// <summary>
    /// Discards the packets that are still waiting, queues <paramref name="lastPacket"/> and closes the connection once it is sent.
    /// Packets written afterwards are ignored.
    /// </summary>
    public void Close(WritablePacket<TClient> lastPacket)
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        while (_outbound.Reader.TryRead(out _))
        {
            Interlocked.Decrement(ref _queued);
        }

        Interlocked.Increment(ref _queued);
        if (!_outbound.Writer.TryWrite(lastPacket))
        {
            Interlocked.Decrement(ref _queued);
        }

        _outbound.Writer.TryComplete();
    }

    /// <summary>Closes the connection now. Safe to call more than once; the disconnect hooks run once.</summary>
    public void Disconnect()
    {
        if (Interlocked.Exchange(ref _disconnected, 1) != 0)
        {
            return;
        }

        // Completing both queues wakes the two loops; the socket closes underneath any read or send still in progress.
        _closing = true;
        _outbound.Writer.TryComplete();
        _mailbox.Complete();
        try
        {
            _socket.Shutdown(SocketShutdown.Both);
        }
        catch (SocketException)
        {
            // The peer has already gone; there is nothing to shut down.
        }
        catch (ObjectDisposedException)
        {
            // Closed by another path.
        }

        _socket.Dispose();
        OnDisconnected();
        _onDisconnected?.Invoke((TClient)this);
        _closed.TrySetResult();
    }

    /// <summary>Runs once the connection is accepted, before any packet is read. The protocol sends its first packet here.</summary>
    protected virtual void OnConnected()
    {
    }

    /// <summary>Runs once when the connection closes.</summary>
    protected virtual void OnDisconnected()
    {
    }

    /// <summary>
    /// Runs for each packet queued for sending, before it is enqueued. The packet-debug log of the game protocol reads it; the default does nothing.
    /// </summary>
    protected virtual void OnPacketQueued(WritablePacket<TClient> packet)
    {
    }

    /// <summary>
    /// Creates the packet for the opcode at the start of the payload, reading it from <paramref name="reader"/>. Returns <c>null</c>
    /// for an opcode the protocol does not handle, and that packet is ignored. Runs on the read loop.
    /// </summary>
    protected abstract ReadablePacket<TClient>? ParsePacket(ref PacketReader reader);

    internal void Start(Action<TClient> onDisconnected)
    {
        _onDisconnected = onDisconnected;
        Task.Run(WriteLoopAsync);
        OnConnected();
        Task.Run(ReadLoopAsync);
    }

    private async Task ReadLoopAsync()
    {
        var pipe = PipeReader.Create(new NetworkStream(_socket, ownsSocket: false));
        try
        {
            while (true)
            {
                var result = await pipe.ReadAsync();
                var buffer = result.Buffer;
                var remaining = buffer;
                while (FrameParser.Next(ref remaining, out var payload) != FrameKind.Incomplete)
                {
                    if (payload.IsEmpty)
                    {
                        continue;
                    }

                    var packet = ParseFrame(payload);
                    if (packet is not null)
                    {
                        await _mailbox.EnqueueAsync(packet);
                    }
                }

                pipe.AdvanceTo(remaining.Start, buffer.End);
                if (result.IsCompleted)
                {
                    break;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException or ChannelClosedException or MalformedPacketException or InvalidDataException)
        {
            // The socket was closed locally, the peer went away, or a frame was malformed. Each one ends the connection.
            _logger.LogDebug(exception, "Read loop of {Endpoint} ended.", _remoteEndPoint);
        }
        finally
        {
            await pipe.CompleteAsync();
            Disconnect();
        }
    }

    /// <summary>Decrypts one frame and parses its first packet. Runs on the read loop.</summary>
    private ReadablePacket<TClient>? ParseFrame(ReadOnlySequence<byte> payload)
    {
        var rented = ArrayPool<byte>.Shared.Rent((int)payload.Length);
        try
        {
            var span = rented.AsSpan(0, (int)payload.Length);
            payload.CopyTo(span);

            var cipher = _cipher;
            if (cipher is not null && !cipher.Decrypt(span))
            {
                throw new InvalidDataException("A packet failed its checksum.");
            }

            var reader = new PacketReader(span);
            var packet = ParsePacket(ref reader);
            if (packet is null)
            {
                return null;
            }

            packet.Bind((TClient)this);
            return packet.Read(ref reader) ? packet : null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            await foreach (var packet in _outbound.Reader.ReadAllAsync())
            {
                Interlocked.Decrement(ref _queued);
                var frame = BuildFrame(packet);
                if (frame.IsEmpty)
                {
                    continue;
                }

                await SendAllAsync(frame);
            }
        }
        catch (Exception exception) when (exception is IOException or SocketException or ObjectDisposedException)
        {
            _logger.LogDebug(exception, "Write loop of {Endpoint} ended.", _remoteEndPoint);
        }
        finally
        {
            Disconnect();
        }
    }

    /// <summary>
    /// Serializes one packet, pads and encrypts it, and writes its header. Returns an empty memory when the packet is not sent:
    /// it cancelled itself, it has no payload, or it could not be written.
    /// </summary>
    private ReadOnlyMemory<byte> BuildFrame(WritablePacket<TClient> packet)
    {
        _writer.Clear();
        _writer.WriteInt16(0);

        try
        {
            if (!packet.WritePayload((TClient)this, _writer))
            {
                return default;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Packet {Packet} could not be written and was not sent.", packet);
            return default;
        }

        var payloadLength = _writer.Length - FrameParser.HeaderSize;
        if (payloadLength <= 0)
        {
            return default;
        }

        var cipher = _cipher;
        var wireLength = cipher?.EncryptedSize(payloadLength) ?? payloadLength;
        var frameLength = FrameParser.HeaderSize + wireLength;
        if (frameLength > MaxFrameLength)
        {
            _logger.LogError("Packet {Packet} is {Length} bytes, which is more than a frame can hold; it was not sent.", packet, frameLength);
            return default;
        }

        _writer.PadTo(frameLength);
        cipher?.Encrypt(_writer.Written.Slice(FrameParser.HeaderSize, wireLength));
        BinaryPrimitives.WriteUInt16LittleEndian(_writer.Written, (ushort)frameLength);
        return _writer.WrittenMemory;
    }

    private async Task SendAllAsync(ReadOnlyMemory<byte> frame)
    {
        var sent = 0;
        while (sent < frame.Length)
        {
            var count = await _socket.SendAsync(frame[sent..], SocketFlags.None);
            if (count == 0)
            {
                throw new IOException("The connection closed while a packet was being sent.");
            }

            sent += count;
        }
    }
}
