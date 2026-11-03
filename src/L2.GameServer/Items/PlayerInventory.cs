#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/itemcontainer/Inventory.java and PlayerInventory.java (the paperdoll: the slot of each body part, the two-handed weapon, the shield, the full armour and the rings and the earrings, and the equip and unequip rules) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Characters;
using L2.GameServer.Data;

namespace L2.GameServer.Items;

/// <summary>
/// The listener of the paperdoll: it is told of each item that is worn and each that comes off, so that the character can apply and remove the item's stat
/// functions and recompute what depends on what it carries.
/// </summary>
public interface IEquipListener
{
    /// <summary>The item was put on, and is in its paperdoll slot.</summary>
    void OnEquipped(ItemInstance item);

    /// <summary>The item came off, and is in the inventory.</summary>
    void OnUnequipped(ItemInstance item);

    /// <summary>A count of an item in the inventory changed, or an item was added or removed: the weight may have changed with it.</summary>
    void OnInventoryChanged();
}

/// <summary>
/// The items of a character: the inventory and the paperdoll. The paperdoll takes the body parts of the items, through the slots of <see cref="Paperdoll"/>,
/// and the rules of the reference decide what a new item displaces: a two-handed weapon and a shield do not go together, a full armour takes the legs, and
/// a ring or an earring takes the free one of its pair.
/// </summary>
public sealed class PlayerInventory : ItemContainer
{
    /// <param name="items">The items the store gives the character.</param>
    /// <param name="nextObjectId">The source of object ids for the items the inventory creates, such as the arrows an agent is given.</param>
    public PlayerInventory(IEnumerable<ItemInstance> items, Func<int>? nextObjectId = null)
        : base(items, nextObjectId)
    {
    }

    /// <summary>The listener of the paperdoll: the character that owns the inventory.</summary>
    public IEquipListener? Listener { get; set; }

    /// <summary>The armour sets of the datapack, which the character's worn pieces are checked against. Empty when the datapack has none.</summary>
    public IReadOnlyList<ArmorSetRules> ArmorSets { get; set; } = [];

    /// <summary>The enchant HP table of the datapack, which an enchanted piece of armour adds its HP from. Empty when the datapack has none.</summary>
    public Data.EnchantHpBonuses EnchantHpBonuses { get; set; } = Data.EnchantHpBonuses.Empty;

    private IReadOnlyList<ItemTemplate>? _wornTemplates;

    /// <summary>
    /// The templates of the worn items, in no particular order, built again after each change of the paperdoll. The armour-set curves read it on every
    /// calculation of an attribute, so it is kept rather than built each time.
    /// </summary>
    public IReadOnlyList<ItemTemplate> WornTemplates =>
        _wornTemplates ??= Items.Where(item => item.IsEquipped).Select(item => item.Template).ToList();

    /// <summary>
    /// Puts the items of the bag in the order the client reports, as the place of each one. An item that is not in this inventory, or that is not in the bag
    /// but worn, keeps its place. The place is saved with the item.
    /// </summary>
    public void ApplyBagOrder(IEnumerable<(int ObjectId, int Order)> order)
    {
        foreach (var (objectId, place) in order)
        {
            if (FindByObjectId(objectId) is { Location: ItemLocation.Inventory } item)
            {
                item.Slot = place;
            }
        }
    }

    /// <summary>The item worn in a paperdoll slot, or null when the slot is empty.</summary>
    public ItemInstance? ItemInSlot(int slot) => Items.FirstOrDefault(item => item.IsEquipped && item.Slot == slot);

    /// <summary>
    /// The attribute bonus of the complete armour set whose chest is worn, or zero when the chest belongs to no complete set. The set is read from the worn
    /// chest, as the reference's armour-set function does, so the bonus follows the paperdoll without a recalculation.
    /// </summary>
    public int ArmorSetBonus(BaseStat attribute)
    {
        if (ItemInSlot(Paperdoll.Chest) is not { } chest)
        {
            return 0;
        }

        foreach (var set in ArmorSets)
        {
            if (set.ContainsChest(chest.Template.Id) && set.IsComplete(WornTemplates))
            {
                return set.Bonus(attribute);
            }
        }

        return 0;
    }

    /// <summary>A change of the items tells the listener, whose weight and penalties depend on what the inventory holds.</summary>
    protected override void OnChanged()
    {
        _wornTemplates = null;
        Listener?.OnInventoryChanged();
    }

    /// <summary>The weapon in the right hand, or null when none is worn.</summary>
    public ItemInstance? Weapon => ItemInSlot(Paperdoll.RightHand);

    /// <summary>
    /// Puts an item on. It displaces what is in the slot it takes, and what the rules of its body part displace. The item must be one the inventory holds
    /// and one a character can wear.
    /// </summary>
    /// <returns>Whether the item is worn after the call. An item that is worn already is worn.</returns>
    public bool Equip(ItemInstance item)
    {
        if (item.IsEquipped)
        {
            return true;
        }

        if (!item.Template.IsEquipable || !Items.Contains(item))
        {
            return false;
        }

        var slot = ChooseSlot(item.Template.BodyPart);
        if (slot is null)
        {
            return false;
        }

        var bodyPart = item.Template.BodyPart;
        Displace(slot.Value);
        if (bodyPart == BodyPart.LRHand)
        {
            Displace(Paperdoll.LeftHand);
        }

        if (bodyPart == BodyPart.LHand && ItemInSlot(Paperdoll.RightHand) is { } weapon && weapon.Template.BodyPart == BodyPart.LRHand)
        {
            Unequip(weapon);
        }

        if (bodyPart == BodyPart.FullArmor)
        {
            Displace(Paperdoll.Legs);
        }

        if (bodyPart == BodyPart.Legs && ItemInSlot(Paperdoll.Chest) is { } fullArmor && fullArmor.Template.BodyPart == BodyPart.FullArmor)
        {
            Unequip(fullArmor);
        }

        item.Location = ItemLocation.Paperdoll;
        item.Slot = slot.Value;
        _wornTemplates = null;
        Listener?.OnEquipped(item);
        return true;
    }

    /// <summary>Takes a worn item off, and puts it in the first place after the inventory's last item.</summary>
    /// <returns>Whether the item was worn, and so came off.</returns>
    public bool Unequip(ItemInstance item)
    {
        if (!item.IsEquipped)
        {
            return false;
        }

        item.Location = ItemLocation.Inventory;
        item.Slot = NextInventorySlot();
        _wornTemplates = null;
        Listener?.OnUnequipped(item);
        return true;
    }

    /// <summary>Takes the item off the slot, when one is worn there.</summary>
    private void Displace(int slot)
    {
        if (ItemInSlot(slot) is { } old)
        {
            Unequip(old);
        }
    }

    /// <summary>
    /// The paperdoll slot a body part takes: the first of its candidate slots that is free, or the first candidate when none is free. A body part that the
    /// paperdoll does not take has no slot.
    /// </summary>
    private int? ChooseSlot(BodyPart bodyPart)
    {
        int[] candidates = bodyPart switch
        {
            BodyPart.RHand or BodyPart.LRHand => [Paperdoll.RightHand],
            BodyPart.LHand => [Paperdoll.LeftHand],
            BodyPart.Head => [Paperdoll.Head],
            BodyPart.Gloves => [Paperdoll.Gloves],
            BodyPart.Chest or BodyPart.AllDress or BodyPart.FullArmor => [Paperdoll.Chest],
            BodyPart.Legs => [Paperdoll.Legs],
            BodyPart.Feet => [Paperdoll.Feet],
            BodyPart.Back => [Paperdoll.Cloak],
            BodyPart.Belt => [Paperdoll.Belt],
            BodyPart.Underwear => [Paperdoll.Under],
            BodyPart.Neck => [Paperdoll.Neck],
            BodyPart.Hair or BodyPart.HairAll => [Paperdoll.Hair],
            BodyPart.Hair2 => [Paperdoll.Hair2],
            BodyPart.REar or BodyPart.LREar => [Paperdoll.Rear, Paperdoll.Lear],
            BodyPart.LEar => [Paperdoll.Lear, Paperdoll.Rear],
            BodyPart.RFinger or BodyPart.LRFinger => [Paperdoll.Rfinger, Paperdoll.Lfinger],
            BodyPart.LFinger => [Paperdoll.Lfinger, Paperdoll.Rfinger],
            BodyPart.RBracelet => [Paperdoll.RBracelet],
            BodyPart.LBracelet => [Paperdoll.LBracelet],
            BodyPart.Deco => [Paperdoll.Deco1, Paperdoll.Deco2, Paperdoll.Deco3, Paperdoll.Deco4, Paperdoll.Deco5, Paperdoll.Deco6],
            _ => [],
        };
        if (candidates.Length == 0)
        {
            return null;
        }

        return candidates.Cast<int?>().FirstOrDefault(slot => ItemInSlot(slot!.Value) is null) ?? candidates[0];
    }
}
