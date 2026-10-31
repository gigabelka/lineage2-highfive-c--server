#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/EnterWorld.java and RequestRestartPoint.java (the packets and the village restart; the other points are refused) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The client enters the world with the character it selected. The reference's packet carries 104 bytes of unknown values and five traceroute
/// addresses. The port reads none of them: they are the client's own report, and nothing in the sandbox uses them.
/// </summary>
internal sealed class EnterWorldPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.EnterWorld();
}

/// <summary>
/// The client asks to return to a point after its death. The point is the type the reference reads as an <c>i32</c>. The packet is dropped when the
/// packet is too short for its value.
/// </summary>
internal sealed class RequestRestartPointPacket : ReadablePacket<GameClient>
{
    private int _pointType;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _pointType = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.RestartAtVillage(_pointType);
}
