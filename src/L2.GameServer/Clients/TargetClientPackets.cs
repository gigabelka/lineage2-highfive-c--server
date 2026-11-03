#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{Action,RequestTargetCanceld}.java (the click on an object and the
// request to drop the target) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The client clicks an object. The object id comes first, then the point of the click, which the port reads and does not use, and the kind of click:
/// zero for a simple click, one for a shift click. The check of the object is the client's own, in <see cref="GameClient.ClickObject"/>.
/// </summary>
internal sealed class ActionPacket : ReadablePacket<GameClient>
{
    /// <summary>The object id, the three coordinates of the click and the kind of click.</summary>
    private const int Length = 4 * sizeof(int) + sizeof(byte);

    private int _objectId;
    private int _actionId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < Length)
        {
            return false;
        }

        _objectId = reader.ReadInt32();
        _ = reader.ReadInt32(); // the origin's x, which the port does not check
        _ = reader.ReadInt32(); // the origin's y
        _ = reader.ReadInt32(); // the origin's z
        _actionId = reader.ReadByte();
        return true;
    }

    public override void Run() => Owner.ClickObject(_objectId, _actionId);
}

/// <summary>
/// The client asks to drop its target. The short says whether the request is a plain cancel (zero), which also stops a cast that can still be stopped,
/// or a removal of the target only.
/// </summary>
internal sealed class RequestTargetCanceldPacket : ReadablePacket<GameClient>
{
    private short _unselect;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(short))
        {
            return false;
        }

        _unselect = reader.ReadInt16();
        return true;
    }

    public override void Run() => Owner.CancelTarget(_unselect);
}
