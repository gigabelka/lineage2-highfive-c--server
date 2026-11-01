#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/RequestExRemoveItemAttribute.java and
// network/serverpackets/{ExShowBaseAttributeCancelWindow,ExBaseAttributeCancelResult}.java (the release of an elemental attribute) (MIT, Copyright (c) 2013
// L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The client releases an elemental attribute of one of its items: the item's object id and the element. The reference's
/// <c>RequestExRemoveItemAttribute</c>; its unused price field is not read.
/// </summary>
internal sealed class RequestExRemoveItemAttributePacket : ReadablePacket<GameClient>
{
    private int _element;
    private int _objectId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < 2 * sizeof(int))
        {
            return false;
        }

        _objectId = reader.ReadInt32();
        _element = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.ReleaseAttribute(_objectId, _element);
}

/// <summary>
/// The items whose elemental attribute the character may release, with the price of each: the number of items, then an object id and a price for each, as
/// the reference's <c>ExShowBaseAttributeCancelWindow</c> writes them. The price is <see cref="ElementalRelease.PriceOf"/>.
/// </summary>
internal sealed class ExShowBaseAttributeCancelWindowPacket(IReadOnlyList<ItemInstance> items) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExShowBaseAttributeCancelWindow);
        writer.WriteInt32(items.Count);
        foreach (var item in items)
        {
            writer.WriteInt32(item.ObjectId);
            writer.WriteInt64(ElementalRelease.PriceOf(item));
        }

        return true;
    }
}

/// <summary>
/// The answer to the release of one attribute: a result of one, the item's object id and the element, as the reference's
/// <c>ExBaseAttributeCancelResult</c> writes them.
/// </summary>
internal sealed class ExBaseAttributeCancelResultPacket(int objectId, int element) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExBaseAttributeCancelResult);
        writer.WriteInt32(1); // the result: the attribute was released
        writer.WriteInt32(objectId);
        writer.WriteInt32(element);
        return true;
    }
}
