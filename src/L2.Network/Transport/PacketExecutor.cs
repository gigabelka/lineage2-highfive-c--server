// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/network/packet/PacketExecutor.java and PacketThreadFactory.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root. The reference runs packets from a shared pool with no order guarantee between the
// packets of one client. Here the packets of one client run in arrival order, and different clients run in parallel.
using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using L2.Network.Packets;

namespace L2.Network.Transport;

/// <summary>
/// The threads that run the <see cref="ReadablePacket{TClient}.Run"/> step. Each client has its own mailbox, and a mailbox
/// is run by at most one thread at a time, so the packets of one client never overlap or reorder. The threads take
/// mailboxes from one shared queue; a mailbox runs at most a fixed batch of packets before it goes back to the end of that
/// queue, so a busy client cannot starve the others.
/// </summary>
public sealed class PacketExecutor : IDisposable
{
    private static readonly TimeSpan JoinTimeout = TimeSpan.FromSeconds(5);

    private readonly BlockingCollection<IPacketMailbox> _ready = new(new ConcurrentQueue<IPacketMailbox>());
    private readonly Thread[] _threads;
    private readonly ILogger _logger;

    public PacketExecutor(int threadCount, System.Threading.ThreadPriority priority, ILogger logger)
    {
        if (threadCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(threadCount), "At least one executor thread is required.");
        }

        _logger = logger;
        _threads = new Thread[threadCount];
        for (var i = 0; i < threadCount; i++)
        {
            _threads[i] = new Thread(Work)
            {
                Name = $"packet-executor-{i}",
                IsBackground = true,
                Priority = priority,
            };
            _threads[i].Start();
        }
    }

    /// <summary>The number of threads that run packets.</summary>
    public int ThreadCount => _threads.Length;

    internal PacketMailbox<TClient> CreateMailbox<TClient>(int capacity) where TClient : Client<TClient> =>
        new(capacity, this, _logger);

    internal void Schedule(IPacketMailbox mailbox) => _ready.TryAdd(mailbox);

    public void Dispose()
    {
        _ready.CompleteAdding();
        foreach (var thread in _threads)
        {
            thread.Join(JoinTimeout);
        }

        _ready.Dispose();
    }

    private void Work()
    {
        foreach (var mailbox in _ready.GetConsumingEnumerable())
        {
            mailbox.Drain();
        }
    }
}

internal interface IPacketMailbox
{
    void Drain();
}

/// <summary>The inbound queue of one client. The capacity is the backpressure limit: a full mailbox stops that client's read loop.</summary>
internal sealed class PacketMailbox<TClient> : IPacketMailbox where TClient : Client<TClient>
{
    private const int BatchSize = 16;

    private readonly Channel<ReadablePacket<TClient>> _packets;
    private readonly PacketExecutor _executor;
    private readonly ILogger _logger;
    private int _scheduled;

    internal PacketMailbox(int capacity, PacketExecutor executor, ILogger logger)
    {
        _packets = Channel.CreateBounded<ReadablePacket<TClient>>(new BoundedChannelOptions(capacity)
        {
            SingleWriter = true,
            FullMode = BoundedChannelFullMode.Wait,
        });
        _executor = executor;
        _logger = logger;
    }

    /// <summary>Queues a packet, waiting while the mailbox is full. Called from the read loop.</summary>
    /// <exception cref="ChannelClosedException">The mailbox was completed because the client disconnected.</exception>
    public async Task EnqueueAsync(ReadablePacket<TClient> packet)
    {
        await _packets.Writer.WriteAsync(packet);
        Schedule();
    }

    /// <summary>Stops accepting packets. Those already queued still run.</summary>
    public void Complete() => _packets.Writer.TryComplete();

    public void Drain()
    {
        for (var i = 0; i < BatchSize && _packets.Reader.TryRead(out var packet); i++)
        {
            try
            {
                packet.Run();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Packet {Packet} failed while it was running.", packet.GetType().Name);
            }
        }

        // Clear the flag before the emptiness check: an enqueue that lands in between then schedules this mailbox again.
        Interlocked.Exchange(ref _scheduled, 0);
        if (_packets.Reader.Count > 0)
        {
            Schedule();
        }
    }

    private void Schedule()
    {
        if (Interlocked.CompareExchange(ref _scheduled, 1, 0) == 0)
        {
            _executor.Schedule(this);
        }
    }
}
