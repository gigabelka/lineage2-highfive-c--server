#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/holders/ItemInfo.java and network/serverpackets/InventoryUpdate.java (a change to
// an item of a character, as the client is told it) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Items;

/// <summary>The three changes an <see cref="ItemUpdate"/> reports. The values are the reference's wire codes.</summary>
public enum ItemUpdateKind
{
    /// <summary>The item was added to the inventory.</summary>
    New = 1,

    /// <summary>The item changed in count, place or enchant level.</summary>
    Modified = 2,

    /// <summary>The item left the inventory.</summary>
    Removed = 3,
}

/// <summary>
/// One change to an item of a character, as the <c>InventoryUpdate</c> packet carries it. The reference takes a snapshot of the item at the moment of the
/// change; the port reads the item when the packet is written, which is the same moment for every change it makes itself.
/// </summary>
public readonly record struct ItemUpdate(ItemInstance Item, ItemUpdateKind Kind);
