#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/instance/Item.java (an item of a character: its object id, its count, its place and its paperdoll slot) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Items;

/// <summary>
/// An item a character owns, with its template resolved. The count, the place and the slot change as the character plays, so the instance is mutable; its
/// identity is its object id. <see cref="Slot"/> is the paperdoll slot when the item is worn, and its place in the inventory when it is not.
/// </summary>
public sealed class ItemInstance(int objectId, ItemTemplate template, long count, int enchantLevel, ItemLocation location, int slot)
{
    /// <summary>The object id of the item, unique on the server.</summary>
    public int ObjectId { get; } = objectId;

    /// <summary>The template of the item: its id, its class and its attributes.</summary>
    public ItemTemplate Template { get; } = template;

    /// <summary>The template id of the item, which is what the trainer and the datapack name.</summary>
    public int ItemId => Template.Id;

    /// <summary>The number of items in the stack. A stack that reaches zero leaves the inventory.</summary>
    public long Count { get; set; } = count;

    /// <summary>
    /// The enchant level. The enchant process comes with M9b; until then the level is as the store gave it, and an administrator may set it with
    /// <c>//enchant</c>.
    /// </summary>
    public int EnchantLevel { get; set; } = enchantLevel;

    /// <summary>Where the item is: the inventory, or worn on the paperdoll.</summary>
    public ItemLocation Location { get; set; } = location;

    /// <summary>The paperdoll slot when the item is worn, or its place in the inventory when it is not.</summary>
    public int Slot { get; set; } = slot;

    /// <summary>Whether the item is worn. A worn item is in the paperdoll slot <see cref="Slot"/>.</summary>
    public bool IsEquipped => Location == ItemLocation.Paperdoll;

    public override string ToString() => $"{Template.Name} ({ObjectId}) x{Count}";
}
