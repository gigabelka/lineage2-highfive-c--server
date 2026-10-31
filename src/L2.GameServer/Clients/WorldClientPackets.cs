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

/// <summary>
/// The client walks to a point. The packet carries the target, the origin the client started from, and the movement mode, which says whether the
/// client moved with the mouse (one) or the cursor keys (zero). The mode is read and not used yet: the cursor keys are not modelled.
/// </summary>
internal sealed class MoveToLocationPacket : ReadablePacket<GameClient>
{
    private const int WordCount = 7;
    private int _targetX;
    private int _targetY;
    private int _targetZ;
    private int _originX;
    private int _originY;
    private int _originZ;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < WordCount * sizeof(int))
        {
            return false;
        }

        _targetX = reader.ReadInt32();
        _targetY = reader.ReadInt32();
        _targetZ = reader.ReadInt32();
        _originX = reader.ReadInt32();
        _originY = reader.ReadInt32();
        _originZ = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.MoveTo(_targetX, _targetY, _targetZ, _originX, _originY, _originZ);
}

/// <summary>
/// The client reports where it is, now and then, while it moves. The packet carries the point, the heading and the vehicle the character rides. The
/// port takes the point; the heading and the vehicle are read past, because the heading is not kept from the client's report and the sandbox has no
/// vehicle.
/// </summary>
internal sealed class ValidatePositionPacket : ReadablePacket<GameClient>
{
    private const int WordCount = 5;
    private int _x;
    private int _y;
    private int _z;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < WordCount * sizeof(int))
        {
            return false;
        }

        _x = reader.ReadInt32();
        _y = reader.ReadInt32();
        _z = reader.ReadInt32();
        reader.ReadInt32(); // the heading
        reader.ReadInt32(); // the vehicle
        return true;
    }

    public override void Run() => Owner.ValidatePosition(_x, _y, _z);
}
