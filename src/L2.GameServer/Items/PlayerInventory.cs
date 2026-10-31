#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/itemcontainer/Inventory.java and PlayerInventory.java (the skeleton: the items, and the paperdoll slot each worn item takes) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Characters;

namespace L2.GameServer.Items;

/// <summary>An item a character owns, with its template resolved. <see cref="Slot"/> is read as in <see cref="StoredItem"/>.</summary>
public sealed record ItemInstance(int ObjectId, ItemTemplate Template, long Count, int EnchantLevel, ItemLocation Location, int Slot)
{
    /// <summary>Whether the item is worn. A worn item is in the paperdoll slot <see cref="Slot"/>.</summary>
    public bool IsEquipped => Location == ItemLocation.Paperdoll;
}

/// <summary>
/// The items of a character. It holds the items as the store gives them and answers the paperdoll lookups the packets need. The equip, unequip and
/// stacking rules, and the weight and the slot limit, come with M9a; until then the inventory only reports what the character has.
/// </summary>
public sealed class PlayerInventory(IEnumerable<ItemInstance> items)
{
    private readonly List<ItemInstance> _items = [.. items];

    /// <summary>Every item the character owns, in the order they were given.</summary>
    public IReadOnlyList<ItemInstance> Items => _items;

    /// <summary>The item worn in a paperdoll slot, or null when the slot is empty.</summary>
    public ItemInstance? ItemInSlot(int slot) => _items.Find(item => item.IsEquipped && item.Slot == slot);

    /// <summary>The weapon in the right hand, or null when none is worn.</summary>
    public ItemInstance? Weapon => ItemInSlot(Paperdoll.RightHand);
}
