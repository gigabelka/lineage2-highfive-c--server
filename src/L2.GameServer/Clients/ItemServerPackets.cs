#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/{SpawnItem,DropItem,GetItem}.java (the layout of the packets that show
// an item on the ground and the pickup of one) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// An item on the ground, as the reference's <c>SpawnItem</c> shows it. The count is written only for a stackable item; the two trailing ints are the
/// zeros the reference writes.
/// </summary>
internal sealed class SpawnItemPacket(GroundItem item) : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.SpawnItem);
        writer.WriteInt32(item.ObjectId);
        writer.WriteInt32(item.DisplayId);
        writer.WriteInt32(item.X);
        writer.WriteInt32(item.Y);
        writer.WriteInt32(item.Z);
        writer.WriteInt32(item.IsStackable ? 1 : 0);
        writer.WriteInt64(item.Count);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
    }
}

/// <summary>
/// An item that a creature has just dropped, as the reference's <c>DropItem</c> shows it to the characters that see the drop: the dropper's object id comes
/// first, then the item as <see cref="SpawnItemPacket"/> writes it, and the last int is the reference's one.
/// </summary>
internal sealed class DropItemPacket(GroundItem item, int dropperObjectId) : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.DropItem);
        writer.WriteInt32(dropperObjectId);
        writer.WriteInt32(item.ObjectId);
        writer.WriteInt32(item.DisplayId);
        writer.WriteInt32(item.X);
        writer.WriteInt32(item.Y);
        writer.WriteInt32(item.Z);
        writer.WriteInt32(item.IsStackable ? 1 : 0);
        writer.WriteInt64(item.Count);
        writer.WriteInt32(1);
    }
}

/// <summary>
/// A character has picked an item up, as the reference's <c>GetItem</c> tells the characters that see it: the character, the item and the point it lay at.
/// </summary>
internal sealed class GetItemPacket(GroundItem item, int playerObjectId) : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.GetItem);
        writer.WriteInt32(playerObjectId);
        writer.WriteInt32(item.ObjectId);
        writer.WriteInt32(item.X);
        writer.WriteInt32(item.Y);
        writer.WriteInt32(item.Z);
    }
}
