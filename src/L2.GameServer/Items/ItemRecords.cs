#nullable enable
namespace L2.GameServer.Items;

/// <summary>
/// Where an item of a character is kept. The item table stores the name in <c>loc</c>: <c>INVENTORY</c>, <c>PAPERDOLL</c>, <c>WAREHOUSE</c> or
/// <c>FREIGHT</c>. The refund is a transient container the reference keeps in the item table too; the port has no merchant to fill it, so its
/// location is only used by the container. The pet and the clan locations come with the milestones that use them.
/// </summary>
public enum ItemLocation
{
    Inventory,
    Paperdoll,
    Warehouse,
    Freight,
    Refund,
}

/// <summary>An elemental attribute of a stored item: its element and the value the attribute enchant has reached.</summary>
public readonly record struct StoredElement(int Element, int Value);

/// <summary>
/// An item row of a character as it is stored. <see cref="Slot"/> is the paperdoll slot when the item is worn, and its place in the inventory when it is
/// not. <see cref="Elementals"/> are the rows of the <c>item_elementals</c> table, which the store reads and writes with the item.
/// </summary>
public sealed record StoredItem(int ObjectId, int ItemId, long Count, int EnchantLevel, ItemLocation Location, int Slot, IReadOnlyList<StoredElement>? Elementals = null)
{
    /// <summary>The elemental attributes of the item. Empty for an item with none.</summary>
    public IReadOnlyList<StoredElement> Elements => Elementals ?? [];
}

/// <summary>An item row about to be inserted for a new character. The store writes the owner, the enchant level zero and the table's defaults.</summary>
public sealed record NewItem(int ObjectId, int ItemId, long Count, ItemLocation Location, int Slot);
