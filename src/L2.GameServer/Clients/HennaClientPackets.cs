#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{RequestHennaItemList,RequestHennaItemInfo,RequestHennaEquip,
// RequestHennaRemoveList,RequestHennaItemRemoveInfo,RequestHennaRemove}.java (the packets of the henna window) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>The client opened the henna window. The packet carries an unused value, which the reference reads and ignores.</summary>
internal sealed class RequestHennaItemListPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining >= sizeof(int))
        {
            reader.ReadInt32();
        }

        return true;
    }

    public override void Run() => Owner.SendHennaEquipList();
}

/// <summary>The client asks for one henna of the window: its dye id.</summary>
internal sealed class RequestHennaItemInfoPacket : ReadablePacket<GameClient>
{
    private int _dyeId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _dyeId = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.SendHennaItemInfo(_dyeId);
}

/// <summary>The client asks to draw a henna: its dye id.</summary>
internal sealed class RequestHennaEquipPacket : ReadablePacket<GameClient>
{
    private int _dyeId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _dyeId = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.EquipHenna(_dyeId);
}

/// <summary>The client opened the window that removes a henna. The packet carries an unused value, which the reference reads and ignores.</summary>
internal sealed class RequestHennaRemoveListPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining >= sizeof(int))
        {
            reader.ReadInt32();
        }

        return true;
    }

    public override void Run() => Owner.SendHennaRemoveList();
}

/// <summary>The client asks for one worn henna of the removal window: its dye id.</summary>
internal sealed class RequestHennaItemRemoveInfoPacket : ReadablePacket<GameClient>
{
    private int _dyeId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _dyeId = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.SendHennaItemRemoveInfo(_dyeId);
}

/// <summary>The client removes a worn henna: its dye id, which the server turns into its slot.</summary>
internal sealed class RequestHennaRemovePacket : ReadablePacket<GameClient>
{
    private int _dyeId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _dyeId = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.RemoveHenna(_dyeId);
}
