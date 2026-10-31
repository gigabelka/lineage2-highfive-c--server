// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/network/packet/WritablePacket.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Transport;

namespace L2.Network.Packets;

/// <summary>
/// A packet to send to a client. <see cref="Write"/> produces the payload; the client adds the length header and the
/// encryption. The payload is written by the write loop of the recipient.
/// </summary>
public abstract class WritablePacket<TClient> where TClient : Client<TClient>
{
    private readonly object _cacheLock = new();
    private volatile bool _broadcast;
    private byte[]? _cache;

    /// <summary>
    /// Declares that the packet is the same for every recipient. The payload is then produced once, and every later send copies
    /// it. Call this before the first send. The packet must write the same bytes for every client.
    /// </summary>
    public void SendInBroadcast() => _broadcast = true;

    /// <summary>
    /// Whether the packet may be dropped when the recipient's queue is longer than the configured threshold and
    /// <c>DropPackets</c> is on. Only packets that a newer packet makes obsolete, such as movement updates, should say yes.
    /// </summary>
    public virtual bool CanBeDropped(TClient client) => false;

    /// <summary>Writes the payload. Returns <c>false</c> to cancel the send.</summary>
    protected abstract bool Write(TClient client, PacketWriter writer);

    internal bool WritePayload(TClient client, PacketWriter writer)
    {
        if (!_broadcast)
        {
            return Write(client, writer);
        }

        lock (_cacheLock)
        {
            if (_cache is null)
            {
                var scratch = new PacketWriter();
                if (!Write(client, scratch))
                {
                    return false;
                }

                _cache = scratch.Written.ToArray();
            }

            writer.WriteBytes(_cache);
            return true;
        }
    }

    public override string ToString() => GetType().Name;
}
