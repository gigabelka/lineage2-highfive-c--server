#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{SendWareHouseDepositList,SendWareHouseWithDrawList}.java (the
// deposit and the withdrawal of a warehouse, each a list of item object ids with their counts) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>One item of a deposit or a withdrawal: its object id and the count.</summary>
internal readonly record struct WarehouseTransfer(int ObjectId, long Count);

/// <summary>
/// The sizes of the warehouse packets. The reference checks that a list holds at most the largest inventory and that every entry is twelve bytes long.
/// </summary>
internal static class WarehousePacketLimits
{
    /// <summary>The largest inventory the item list packet allows, which bounds a list of transfers too.</summary>
    public const int MaximumItems = 250;

    /// <summary>The bytes of one entry: the object id and the count.</summary>
    public const int EntryLength = sizeof(int) + sizeof(long);
}

/// <summary>
/// The client deposits items into the warehouse it has open. The reference's <c>SendWareHouseDepositList</c>: a count, then an object id and a count for
/// each item. A list that does not match the packet is ignored whole, as the reference ignores it.
/// </summary>
internal sealed class SendWareHouseDepositListPacket : ReadablePacket<GameClient>
{
    private WarehouseTransfer[]? _items;

    public override bool Read(ref PacketReader reader)
    {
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
            Owner.DepositToWarehouse(_items);
        }
    }
}

/// <summary>
/// The client withdraws items from the warehouse it has open. The reference's <c>SendWareHouseWithDrawList</c>: a count, then an object id and a count
/// for each item. The reference allows a zero count here and refuses it in the handler, which the port does too.
/// </summary>
internal sealed class SendWareHouseWithDrawListPacket : ReadablePacket<GameClient>
{
    private WarehouseTransfer[]? _items;

    public override bool Read(ref PacketReader reader)
    {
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
            if (objectId < 1 || itemCount < 0)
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
            Owner.WithdrawFromWarehouse(_items);
        }
    }
}
