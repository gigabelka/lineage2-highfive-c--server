#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/instance/Item.java (the item on the ground: its position, its dropper, its
// spawn into the world and its pickup) and network/serverpackets/{SpawnItem,DropItem,GetItem}.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.World;

namespace L2.GameServer.Items;

/// <summary>
/// An item that lies on the ground: the item instance a monster dropped, as the world sees it. The object id is the item's object id, as in the
/// reference, where <c>Item</c> is itself a world object; the count is the whole stack, and the template is the item's.
/// </summary>
public sealed class GroundItem : WorldObject
{
    /// <summary>The id of the creature that dropped the item, while the item is being shown for the first time. Zero afterwards.</summary>
    private int _dropperObjectId;

    internal GroundItem(WorldRegistry registry, int objectId, ItemTemplate template, long count, int dropperObjectId)
        : base(registry, objectId, template.Name)
    {
        Template = template;
        Count = count;
        _dropperObjectId = dropperObjectId;
    }

    /// <summary>The template of the item on the ground.</summary>
    public ItemTemplate Template { get; }

    /// <summary>The template id of the item, which is what the client and the datapack name.</summary>
    public int ItemId => Template.Id;

    /// <summary>The item id the client draws.</summary>
    public int DisplayId => Template.DisplayId;

    /// <summary>The number of items the stack holds.</summary>
    public long Count { get; }

    /// <summary>Whether the client shows the count of the stack.</summary>
    public bool IsStackable => Template.Stackable;

    /// <summary>
    /// The creature that dropped the item, while the spawn is being shown: the characters that see it are told <c>DropItem</c> with the dropper, as
    /// the reference's <c>Item.sendInfo</c> does. It is cleared after the spawn, so a character that comes later is told <c>SpawnItem</c>.
    /// </summary>
    public int DropperObjectId
    {
        get => _dropperObjectId;
        internal set => _dropperObjectId = value;
    }

    /// <summary>The game tick at which the item is removed from the world, or null when it stays. <c>AutoDestroyDroppedItemAfter</c> decides it.</summary>
    public int? DestroyTick { get; internal set; }
}
