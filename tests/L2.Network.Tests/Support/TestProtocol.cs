using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using L2.Network.Config;
using L2.Network.Crypto;
using L2.Network.Packets;
using L2.Network.Transport;
using Microsoft.Extensions.Logging.Abstractions;

namespace L2.Network.Tests.Support;

/// <summary>Collects what the packets of the test protocol did. Packets run on executor threads, so the collection is concurrent.</summary>
internal sealed class Recorder
{
    private readonly ConcurrentQueue<int> _values = new();

    /// <summary>Packets that wait for this gate block their executor thread until it is opened.</summary>
    public TaskCompletionSource<bool> Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int Count => _values.Count;

    public int[] Values => _values.ToArray();

    public void Record(int value) => _values.Enqueue(value);

    public bool Contains(int value) => _values.Contains(value);

    public void OpenGate() => Gate.TrySetResult(true);
}

/// <summary>The test protocol: opcode 1 echoes an int, opcode 2 waits on the gate, opcode 7 switches on the game cipher.</summary>
internal sealed class TestClient : Client<TestClient>
{
    private const byte EchoOpcode = 0x01;
    private const byte BlockOpcode = 0x02;
    private const byte ProtocolVersionOpcode = 0x07;

    private int _disconnects;

    public TestClient(Socket socket, NetworkConfig config, PacketExecutor executor, Recorder recorder)
        : base(socket, config, executor, NullLogger.Instance)
    {
        Recorder = recorder;
    }

    public Recorder Recorder { get; }

    /// <summary>Runs once the connection starts, before any packet is read. Tests use it to send the first packet.</summary>
    public Action<TestClient>? Connected { get; set; }

    /// <summary>The key that the game cipher uses when the client sends its protocol version.</summary>
    public byte[]? GameKey { get; set; }

    /// <summary>How many times the disconnect hook ran. It must be one.</summary>
    public int DisconnectHookRuns => Volatile.Read(ref _disconnects);

    protected override void OnConnected() => Connected?.Invoke(this);

    protected override void OnDisconnected() => Interlocked.Increment(ref _disconnects);

    protected override ReadablePacket<TestClient>? ParsePacket(ref PacketReader reader) => reader.ReadByte() switch
    {
        EchoOpcode => new EchoPacket(),
        BlockOpcode => new BlockPacket(),
        ProtocolVersionOpcode => new ProtocolVersionPacket(),
        _ => null,
    };
}

internal sealed class EchoPacket : ReadablePacket<TestClient>
{
    private int _value;

    public override bool Read(ref PacketReader reader)
    {
        _value = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.Recorder.Record(_value);
}

internal sealed class BlockPacket : ReadablePacket<TestClient>
{
    public override bool Read(ref PacketReader reader)
    {
        reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.Recorder.Gate.Task.Wait();
}

/// <summary>The first packet of a game connection. It switches the cipher on and answers with the key packet.</summary>
internal sealed class ProtocolVersionPacket : ReadablePacket<TestClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run()
    {
        Owner.Cipher = new GameCipher(Owner.GameKey ?? throw new InvalidOperationException("The test set no game key."));
        Owner.WritePacket(new RawPacket(KeyPacket));
    }

    private static readonly byte[] KeyPacket = [0x2e, 0x01, 0x02, 0x03, 0x04];
}

/// <summary>A packet whose bytes are sent as they are. The shared array is not copied, so large test packets stay cheap.</summary>
internal sealed class RawPacket : WritablePacket<TestClient>
{
    private readonly byte[] _bytes;
    private readonly bool _droppable;

    public RawPacket(byte[] bytes, bool droppable = false)
    {
        _bytes = bytes;
        _droppable = droppable;
    }

    public override bool CanBeDropped(TestClient client) => _droppable;

    protected override bool Write(TestClient client, PacketWriter writer)
    {
        writer.WriteBytes(_bytes);
        return true;
    }
}

/// <summary>Starts a listener on a free loopback port with a test protocol and keeps track of what it created.</summary>
internal sealed class TestServer : IAsyncDisposable
{
    private readonly ConcurrentBag<TestClient> _clients = new();

    private TestServer(NetworkConfig config, Action<TestClient>? configure, int threads)
    {
        Config = config;
        Executor = new PacketExecutor(threads, ThreadPriority.Normal, NullLogger.Instance);
        Listener = new ConnectionListener<TestClient>(
            new IPEndPoint(IPAddress.Loopback, 0),
            socket => Create(socket, configure),
            config,
            Executor,
            NullLogger.Instance);
    }

    public NetworkConfig Config { get; }

    public PacketExecutor Executor { get; }

    public ConnectionListener<TestClient> Listener { get; }

    public Recorder Recorder { get; } = new();

    public IReadOnlyCollection<TestClient> Clients => _clients;

    public static TestServer Start(NetworkConfig? config = null, Action<TestClient>? configure = null, int threads = 2)
    {
        var server = new TestServer(config ?? DefaultConfig(), configure, threads);
        server.Listener.Start();
        return server;
    }

    public static NetworkConfig DefaultConfig() => new(
        ShutdownWaitTime: TimeSpan.FromSeconds(2),
        ThreadPriority: ThreadPriority.Normal,
        DropPackets: false,
        DropPacketThreshold: 250,
        ThreadPoolSize: 2,
        PacketBacklog: 256,
        ListenBacklog: 16);

    public async Task<Peer> ConnectPeerAsync() => await Peer.ConnectAsync(Listener.LocalEndPoint);

    public async ValueTask DisposeAsync()
    {
        Recorder.OpenGate();
        await Listener.StopAsync();
        Executor.Dispose();
    }

    private TestClient Create(Socket socket, Action<TestClient>? configure)
    {
        var client = new TestClient(socket, Config, Executor, Recorder);
        configure?.Invoke(client);
        _clients.Add(client);
        return client;
    }
}

/// <summary>The other end of a connection: sends and reads raw frames the way a client would.</summary>
internal sealed class Peer : IAsyncDisposable
{
    private readonly NetworkStream _stream;

    private Peer(Socket socket)
    {
        _stream = new NetworkStream(socket, ownsSocket: true);
    }

    public static async Task<Peer> ConnectAsync(IPEndPoint endpoint)
    {
        var socket = new Socket(endpoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(endpoint);
        return new Peer(socket);
    }

    /// <summary>Frames a payload with its two-byte length, which counts the header itself.</summary>
    public static byte[] Frame(params byte[] payload)
    {
        var frame = new byte[payload.Length + 2];
        BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)frame.Length);
        payload.CopyTo(frame, 2);
        return frame;
    }

    public async Task SendAsync(ReadOnlyMemory<byte> bytes) => await _stream.WriteAsync(bytes);

    /// <summary>Reads one complete frame and returns its payload, or <c>null</c> when the server closed the connection first.</summary>
    public async Task<byte[]?> ReadFrameAsync(TimeSpan? timeout = null)
    {
        using var cancellation = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(5));
        var header = new byte[2];
        if (!await ReadFullyAsync(header, cancellation.Token))
        {
            return null;
        }

        var payload = new byte[BinaryPrimitives.ReadUInt16LittleEndian(header) - 2];
        if (!await ReadFullyAsync(payload, cancellation.Token))
        {
            return null;
        }

        return payload;
    }

    /// <summary>True when the server closes the connection within the timeout and sends nothing else.</summary>
    public async Task<bool> WaitForCloseAsync(TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        var one = new byte[1];
        try
        {
            return await _stream.ReadAsync(one, cancellation.Token) == 0;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    public ValueTask DisposeAsync()
    {
        _stream.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task<bool> ReadFullyAsync(byte[] buffer, CancellationToken cancellation)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var count = await _stream.ReadAsync(buffer.AsMemory(read), cancellation);
            if (count == 0)
            {
                return false;
            }

            read += count;
        }

        return true;
    }
}

internal static class Wait
{
    /// <summary>Polls until the condition holds, failing with a timeout instead of hanging the test run.</summary>
    public static async Task UntilAsync(Func<bool> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("The condition was not met in time.");
            }

            await Task.Delay(5);
        }
    }
}
