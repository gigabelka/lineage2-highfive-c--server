// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/network/packet/ReadablePacket.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Transport;

namespace L2.Network.Packets;

/// <summary>
/// A packet received from a client. <see cref="Read"/> runs on the read loop: it copies every field it needs out of the
/// payload, because the payload buffer is reused as soon as the call returns. <see cref="Run"/> runs later on an executor
/// thread, and the executor runs the packets of one client one after another in the order they arrived.
/// </summary>
public abstract class ReadablePacket<TClient> where TClient : Client<TClient>
{
    private TClient? _owner;

    /// <summary>The client that sent the packet.</summary>
    /// <exception cref="InvalidOperationException">The packet has not been bound to a client yet.</exception>
    protected TClient Owner => _owner ?? throw new InvalidOperationException("The packet has not been bound to a client.");

    internal void Bind(TClient owner) => _owner = owner;

    /// <summary>Parses the payload. Runs on the read loop, so it must not block.</summary>
    /// <returns><c>true</c> to queue the packet for <see cref="Run"/>; <c>false</c> to discard it.</returns>
    public abstract bool Read(ref PacketReader reader);

    /// <summary>Acts on the fields that <see cref="Read"/> copied out. Runs on an executor thread.</summary>
    public abstract void Run();
}
