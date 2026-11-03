#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Player.java (doPickupItem and doAutoLoot), entity/item/instance/Item.java
// (pickupMe) and network/serverpackets/GetItem.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// The items a character gains from the world: the item a monster drops straight into its inventory when the automatic looting is on, and the item it
/// picks up from the ground. Both end in the inventory with an <c>InventoryUpdate</c>; a pickup is shown to the characters near it with <c>GetItem</c>
/// before the item leaves the world.
/// </summary>
public sealed partial class Player
{
    /// <summary>The distance at which a ground item is within reach, before the character's collision radius is added, as the reference's pickup offset.</summary>
    public const int PickUpOffset = 36;

    /// <summary>
    /// Gives the character an item and tells its client, as the reference's <c>addItem</c> does. The update is a new item when it took a place of its own,
    /// and a changed one when it joined a stack the character carried.
    /// </summary>
    public ItemInstance ReceiveItem(ItemTemplate template, long count)
    {
        var stacked = template.Stackable && Inventory.FindByItemId(template.Id) is not null;
        var item = Inventory.AddItem(template, count);
        Notifier?.SendItemChanges([new ItemUpdate(item, stacked ? ItemUpdateKind.Modified : ItemUpdateKind.New)]);
        return item;
    }

    /// <summary>Whether the character has a free inventory place for the item: a stack that already exists needs none.</summary>
    public bool HasRoomFor(ItemTemplate template) =>
        template.QuestItem
        || (template.Stackable && Inventory.FindByItemId(template.Id) is not null)
        || NonQuestItemCount < InventoryLimit;

    /// <summary>
    /// Picks an item up from the ground, as the reference's <c>doPickupItem</c> does. The characters that see the character are shown <c>GetItem</c>, the
    /// item leaves the world, and its count joins the inventory. A dead character, an item that is no longer there and a full inventory refuse it.
    /// </summary>
    /// <returns>Whether the item was picked up.</returns>
    public bool PickUp(GroundItem target)
    {
        if (IsDead || !target.IsSpawned)
        {
            return false;
        }

        if (!HasRoomFor(target.Template))
        {
            Notifier?.SendMessage("Your inventory is full.");
            return false;
        }

        var template = target.Template;
        var count = target.Count;

        // The reference broadcasts GetItem before the item leaves the world, to the picker and to everyone who sees it.
        Notifier?.SeeItemPicked(target, ObjectId);
        foreach (var other in WorldVisibility.VisibleFrom(this))
        {
            if (other is Player watcher)
            {
                watcher.Notifier?.SeeItemPicked(target, ObjectId);
            }
        }

        target.DecayMe();
        ReceiveItem(template, count);
        return true;
    }
}
