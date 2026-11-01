#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/itemcontainer/{Warehouse,PlayerWarehouse,PlayerFreight,PlayerRefund}.java (the
// containers of a stored item, of a package and of the last purchases) (MIT, Copyright (c) 2013 L2jMobius; PlayerRefund.java carries the GNU General
// Public License header, see PLAN.md, Licensing).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.Items;

/// <summary>The kinds the warehouse window packets name, as the reference's <c>WareHouseDepositList</c> constants: a private warehouse and a freight share one.</summary>
public static class WarehouseWindowTypes
{
    public const int Private = 1;
    public const int Castle = 3;
    public const int Clan = 4;
    public const int Freight = 1;
}

/// <summary>
/// A container of items a character keeps somewhere other than its inventory. The reference's warehouse classes only fix the location and the capacity;
/// the adding, the stacking and the transfer are the base container's.
/// </summary>
public abstract class Warehouse : ItemContainer
{
    /// <param name="owner">The character the items belong to, which the capacity reads.</param>
    /// <param name="items">The items the store gives the container.</param>
    /// <param name="nextObjectId">The source of object ids for the items a transfer splits off. Null when none is needed.</param>
    protected Warehouse(Player owner, IEnumerable<ItemInstance> items, Func<int>? nextObjectId)
        : base(items, nextObjectId)
    {
        Owner = owner;
    }

    /// <summary>The character the items belong to.</summary>
    public Player Owner { get; }

    /// <summary>Whether the container has room for the given number of new places.</summary>
    public abstract bool ValidateCapacity(long slots);

    /// <summary>Whether the container has room for the weight of what is about to be added. A warehouse is unbounded in weight, as the reference's is.</summary>
    public virtual bool ValidateWeight(long weight) => true;
}

/// <summary>
/// The private warehouse of a character: the items it stored at a warehouse keeper. Its capacity is the shipped slots of its race plus the
/// <c>whLimit</c> statistic of its worn items.
/// </summary>
public sealed class PlayerWarehouse(Player owner, IEnumerable<ItemInstance> items, Func<int>? nextObjectId = null)
    : Warehouse(owner, items, nextObjectId)
{
    /// <inheritdoc />
    public override ItemLocation BaseLocation => ItemLocation.Warehouse;

    /// <summary>The number of places the warehouse has.</summary>
    public int Limit => Owner.WarehouseLimit;

    /// <inheritdoc />
    public override bool ValidateCapacity(long slots) => Items.Count + slots <= Limit;
}

/// <summary>
/// The freight of a character: the packages another character of the same account sent it. Its capacity is the shipped number of freight slots plus the
/// <c>freightLimit</c> statistic. The reference restores it from the same item table under its own location.
/// </summary>
public sealed class PlayerFreight(Player owner, IEnumerable<ItemInstance> items, Func<int>? nextObjectId = null)
    : Warehouse(owner, items, nextObjectId)
{
    /// <inheritdoc />
    public override ItemLocation BaseLocation => ItemLocation.Freight;

    /// <summary>The number of places the freight has.</summary>
    public int Limit => Owner.FreightLimit;

    /// <inheritdoc />
    public override bool ValidateCapacity(long slots) => Items.Count + slots <= Limit;

    /// <summary>The weight of freight is not counted against the character, as the reference does not count it.</summary>
    public override bool ValidateWeight(long weight) => true;
}

/// <summary>
/// The freight of a character that is not in the world, as the reference's <c>PlayerFreight(int objectId)</c>: the rows the store read and the shipped
/// number of places, since an offline character has no worn items to raise the limit. A package is deposited into this container and the rows are written
/// back under the recipient's id.
/// </summary>
public sealed class StoredFreight(int limit, IEnumerable<ItemInstance> items, Func<int>? nextObjectId = null)
    : ItemContainer(items, nextObjectId)
{
    /// <summary>The number of places the freight has.</summary>
    public int Limit { get; } = limit;

    /// <inheritdoc />
    public override ItemLocation BaseLocation => ItemLocation.Freight;

    /// <summary>Whether the container has room for the given number of new places.</summary>
    public bool ValidateCapacity(long slots) => Items.Count + slots <= Limit;
}

/// <summary>
/// The refund container: the last items a character bought from a merchant, so that it may sell them back. The reference keeps the newest twelve and
/// destroys the oldest beyond them. The port has no merchant yet, so nothing fills it; the container is here for the merchant that comes with the
/// trading milestone.
/// </summary>
public sealed class PlayerRefund(Player owner, Func<int>? nextObjectId = null) : Warehouse(owner, [], nextObjectId)
{
    /// <summary>The number of items the reference keeps.</summary>
    public const int MaximumItems = 12;

    /// <inheritdoc />
    public override ItemLocation BaseLocation => ItemLocation.Refund;

    /// <summary>The refund holds at most <see cref="MaximumItems"/> items, so no capacity check is needed.</summary>
    public override bool ValidateCapacity(long slots) => Items.Count + slots <= MaximumItems;

    /// <summary>Drops the oldest item when the container has more than the reference keeps.</summary>
    protected override void OnItemAdded(ItemInstance item)
    {
        while (Items.Count > MaximumItems)
        {
            DestroyItem(Items[0], Items[0].Count);
        }
    }
}
