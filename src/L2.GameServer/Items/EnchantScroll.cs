#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/enchant/{AbstractEnchantItem,EnchantScroll,EnchantSupportItem}.java (the scroll and the support item of an enchant: their grade, their maximum level, their bonus and the checks the target must pass) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Items;

/// <summary>
/// What an enchant scroll or a support item knows: the item id it is, the grade it enchants, the highest level it reaches and the chance it adds. The
/// reference's <c>AbstractEnchantItem</c>.
/// </summary>
public abstract class AbstractEnchantItem(int id, ItemGrade grade, int maxEnchant, double bonusRate)
{
    /// <summary>The item id of the scroll or the support item.</summary>
    public int Id { get; } = id;

    /// <summary>The grade of the item it enchants.</summary>
    public ItemGrade Grade { get; } = grade;

    /// <summary>The highest enchant level it is used at, or 0 for no limit.</summary>
    public int MaxEnchant { get; } = maxEnchant;

    /// <summary>The chance it adds to the item group's, in percent.</summary>
    public double BonusRate { get; } = bonusRate;

    /// <summary>Whether it enchants a weapon, as opposed to armour and the accessories.</summary>
    public abstract bool IsWeapon { get; }

    /// <summary>
    /// Whether the item can be enchanted with this scroll: it must be enchantable, of the second type this kind of scroll takes, of the scroll's grade,
    /// and below the scroll's maximum level.
    /// </summary>
    public virtual bool IsValid(ItemInstance? target, EnchantSupportItem? support)
    {
        if (target is null || !target.Template.EnchantEnabled)
        {
            return false;
        }

        var type2 = target.Template.Type2;
        var typeAllowed = type2 == ItemTemplate.Type2Weapon
            ? IsWeapon
            : type2 is ItemTemplate.Type2ShieldArmor or ItemTemplate.Type2Accessory && !IsWeapon;
        if (!typeAllowed)
        {
            return false;
        }

        if (MaxEnchant != 0 && target.EnchantLevel >= MaxEnchant)
        {
            return false;
        }

        return Grade == target.Template.Grade;
    }
}

/// <summary>
/// An enchant scroll. Its kind comes from the item's <c>etcitem_type</c>: a weapon scroll, an armour scroll, a blessed one, and a safe one
/// (the ancient crystal scrolls). A scroll may name the items it takes, and a scroll group, which the chance table is looked up by.
/// </summary>
public sealed class EnchantScroll : AbstractEnchantItem
{
    private readonly Dictionary<int, int> _items = [];

    public EnchantScroll(int id, ItemGrade grade, int maxEnchant, double bonusRate, EtcItemType scrollType, int scrollGroupId)
        : base(id, grade, maxEnchant, bonusRate)
    {
        IsWeapon = scrollType is EtcItemType.ScrlEnchantWp or EtcItemType.BlessScrlEnchantWp or EtcItemType.AncientCrystalEnchantWp;
        IsBlessed = scrollType is EtcItemType.BlessScrlEnchantWp or EtcItemType.BlessScrlEnchantAm;
        IsSafe = scrollType is EtcItemType.AncientCrystalEnchantWp or EtcItemType.AncientCrystalEnchantAm;
        ScrollGroupId = scrollGroupId;
    }

    /// <inheritdoc />
    public override bool IsWeapon { get; }

    /// <summary>Whether a failure leaves the enchant level as it was (the ancient crystal scrolls).</summary>
    public bool IsSafe { get; }

    /// <summary>Whether a failure takes the enchant level to zero (the blessed scrolls).</summary>
    public bool IsBlessed { get; }

    /// <summary>The scroll group whose chance table applies, 0 when the file names none.</summary>
    public int ScrollGroupId { get; }

    /// <summary>The items this scroll takes and their own scroll group, or empty when it takes whatever its grade matches.</summary>
    public IReadOnlyDictionary<int, int> Items => _items;

    /// <summary>Limits the scroll to an item, with an optional scroll group of its own (-1 for the scroll's).</summary>
    public void AddItem(int itemId, int altScrollGroupId) => _items[itemId] = altScrollGroupId > -1 ? altScrollGroupId : ScrollGroupId;

    /// <summary>
    /// The scroll's own checks, then the item list and the support item: a blessed scroll takes none, and a support item must fit the same kind.
    /// </summary>
    public override bool IsValid(ItemInstance? target, EnchantSupportItem? support)
    {
        if (target is null)
        {
            return false;
        }

        if (_items.Count > 0 && !_items.ContainsKey(target.ItemId))
        {
            return false;
        }

        if (support is not null)
        {
            if (IsBlessed || !support.IsValid(target, null) || support.IsWeapon != IsWeapon)
            {
                return false;
            }
        }

        return base.IsValid(target, support);
    }
}

/// <summary>A support item: an increase-enchant-property scroll, which adds its bonus rate to the chance of the scroll it is used with.</summary>
public sealed class EnchantSupportItem(int id, ItemGrade grade, int maxEnchant, double bonusRate, EtcItemType supportType)
    : AbstractEnchantItem(id, grade, maxEnchant, bonusRate)
{
    /// <inheritdoc />
    public override bool IsWeapon { get; } = supportType == EtcItemType.ScrlIncEnchantPropWp;
}
