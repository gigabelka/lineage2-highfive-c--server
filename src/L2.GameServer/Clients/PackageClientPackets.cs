#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{RequestPackageSendableItemList,RequestPackageSend}.java (the two
// steps of sending a freight package to another character of the account) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The client chose the character of its account a package is meant for and asks for the items it may send. The reference's
/// <c>RequestPackageSendableItemList</c>: the recipient's object id. The reference answers with the list without checking the id; the deposit packet itself
/// checks it.
/// </summary>
internal sealed class RequestPackageSendableItemListPacket : ReadablePacket<GameClient>
{
    private int _recipientObjectId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _recipientObjectId = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.SendPackageSendableItems(_recipientObjectId);
}

/// <summary>
/// The client sends a package: the recipient's object id, the number of items, and an object id and a count for each. The reference's
/// <c>RequestPackageSend</c>. The reference accepts a zero count and refuses it later; the port refuses the whole packet, as it does for a deposit.
/// </summary>
internal sealed class RequestPackageSendPacket : ReadablePacket<GameClient>
{
    private WarehouseTransfer[]? _items;
    private int _recipientObjectId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < 2 * sizeof(int))
        {
            return false;
        }

        _recipientObjectId = reader.ReadInt32();
        var count = reader.ReadInt32();
        if (count is <= 0 or > WarehousePacketLimits.MaximumItems || count * WarehousePacketLimits.EntryLength != reader.Remaining)
        {
            return false;
        }

        var items = new WarehouseTransfer[count];
        for (var index = 0; index < count; index++)
        {
            var objectId = reader.ReadInt32();
            var itemCount = reader.ReadInt64();
            if (objectId < 1 || itemCount < 1)
            {
                return false;
            }

            items[index] = new WarehouseTransfer(objectId, itemCount);
        }

        _items = items;
        return true;
    }

    public override void Run()
    {
        if (_items is not null)
        {
            Owner.SendPackage(_recipientObjectId, _items);
        }
    }
}
