#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/itemcontainer/ItemContainer.java (the items of a container, the adding with stacking, and the destruction of a count) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Items;

/// <summary>
/// A set of items: the items a character holds, with the rules for adding a count, which stacks a stackable item onto the one it already has, and for
/// destroying a count. The object ids of the new items come from the source the container is given.
/// </summary>
public abstract class ItemContainer
{
    private readonly List<ItemInstance> _items;
    private readonly Func<int> _nextObjectId;

    /// <param name="items">The items the container starts with, as the store gives them.</param>
    /// <param name="nextObjectId">The source of object ids for the items the container creates. A container that never creates items may have none.</param>
    protected ItemContainer(IEnumerable<ItemInstance> items, Func<int>? nextObjectId)
    {
        _items = [.. items];
        _nextObjectId = nextObjectId ?? (() => throw new InvalidOperationException("This container creates no items, so it has no source of object ids."));
    }

    /// <summary>Every item of the container, in the order they were given or created.</summary>
    public IReadOnlyList<ItemInstance> Items => _items;

    /// <summary>The number of items of a template id, over every stack and every place.</summary>
    public long GetItemCount(int itemId) => _items.Where(item => item.ItemId == itemId).Sum(item => item.Count);

    /// <summary>The first item of a template id, or null when the container has none.</summary>
    public ItemInstance? FindByItemId(int itemId) => _items.Find(item => item.ItemId == itemId);

    /// <summary>The item of an object id, or null when the container has none. A packet names an item by its object id, which survives a change of place.</summary>
    public ItemInstance? FindByObjectId(int objectId) => _items.Find(item => item.ObjectId == objectId);

    /// <summary>The weight of everything in the container: the weight of each item times its count.</summary>
    public long Weight => _items.Sum(item => (long)item.Template.Weight * item.Count);

    /// <summary>
    /// Adds a count of an item. A stackable item joins the stack of its id in the inventory when there is one; otherwise a new item takes the first place
    /// after the others in the inventory and a new object id.
    /// </summary>
    /// <returns>The item that holds the count.</returns>
    public ItemInstance AddItem(ItemTemplate template, long count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (template.Stackable && _items.Find(item => item.ItemId == template.Id && !item.IsEquipped) is { } stack)
        {
            stack.Count += count;
            return stack;
        }

        var item = new ItemInstance(_nextObjectId(), template, count, 0, ItemLocation.Inventory, NextInventorySlot());
        _items.Add(item);
        OnChanged();
        return item;
    }

    /// <summary>
    /// Destroys a count of an item by its id, taking it from the stacks the container holds. Nothing is destroyed when the container holds fewer than the
    /// count, so a caller that needs the items to be there checks first, and a caller that spends them does not have to.
    /// </summary>
    /// <returns>Whether the count was destroyed.</returns>
    public bool ConsumeItem(int itemId, long count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (GetItemCount(itemId) < count)
        {
            return false;
        }

        var remaining = count;
        foreach (var stack in _items.Where(item => item.ItemId == itemId).ToList())
        {
            var taken = Math.Min(stack.Count, remaining);
            DestroyItem(stack, taken);
            remaining -= taken;
            if (remaining == 0)
            {
                break;
            }
        }

        return true;
    }

    /// <summary>
    /// Destroys a count of an item. A stack that reaches zero leaves the container. Destroying more than the stack holds destroys the stack.
    /// </summary>
    public void DestroyItem(ItemInstance item, long count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (!_items.Contains(item))
        {
            return;
        }

        if (count >= item.Count)
        {
            item.Count = 0;
            _items.Remove(item);
        }
        else
        {
            item.Count -= count;
        }

        OnChanged();
    }

    /// <summary>
    /// Called after the container's items change in count or in number: the weight changes with them. A container that depends on its weight overrides it;
    /// the base container does nothing.
    /// </summary>
    protected virtual void OnChanged()
    {
    }

    /// <summary>The place after the last item of the inventory: the slot a new or an unworn item takes.</summary>
    protected int NextInventorySlot()
    {
        var used = _items.Where(item => !item.IsEquipped).Select(item => item.Slot).ToList();
        return used.Count == 0 ? 0 : used.Max() + 1;
    }
}
