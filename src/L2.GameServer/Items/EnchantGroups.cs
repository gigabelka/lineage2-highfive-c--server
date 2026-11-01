#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/enchant/{EnchantItemGroup,EnchantRateItem,EnchantScrollGroup}.java and data/holders/RangeChanceHolder.java (the chance of a scroll group at an enchant level, and the item rules that pick the group) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Items;

/// <summary>A range of enchant levels and the chance, in percent, of a success at a level in it.</summary>
public sealed record EnchantChance(int Min, int Max, double Chance);

/// <summary>The chances of an <c>enchantRateGroup</c> of <c>EnchantItemGroups.xml</c>: the range the item's current enchant level falls in decides the chance.</summary>
public sealed class EnchantItemGroup(string name, IReadOnlyList<EnchantChance> chances)
{
    /// <summary>The name the scroll group's rate item refers to.</summary>
    public string Name { get; } = name;

    /// <summary>
    /// The chance at an enchant level: the range that holds it, or the last range's chance when no range does, as the reference falls back.
    /// </summary>
    public double ChanceAt(int enchantLevel)
    {
        foreach (var chance in chances)
        {
            if (chance.Min <= enchantLevel && chance.Max >= enchantLevel)
            {
                return chance.Chance;
            }
        }

        return chances.Count > 0 ? chances[^1].Chance : -1;
    }
}

/// <summary>
/// The item rules of an <c>enchantRate</c> of a scroll group: the item ids, a body-part mask and the magic-weapon flag, each optional. The first rate
/// whose rules the item passes names its item group, and the item group's chance is the scroll's chance.
/// </summary>
public sealed class EnchantRateItem(string groupName)
{
    private readonly HashSet<int> _items = [];

    /// <summary>The item group the rate refers to.</summary>
    public string GroupName { get; } = groupName;

    /// <summary>The body parts the item must be worn on, as the mask of <see cref="BodyPart"/>, or 0 for any.</summary>
    public BodyPart Slots { get; private set; }

    /// <summary>Whether the item must be a magic weapon, when the file says so, and null when it says nothing.</summary>
    public bool? MagicWeapon { get; private set; }

    /// <summary>The item ids the rate takes, or empty for any.</summary>
    public IReadOnlyCollection<int> Items => _items;

    /// <summary>Limits the rate to one item id.</summary>
    public void AddItem(int itemId) => _items.Add(itemId);

    /// <summary>Adds the body part the item must be worn on.</summary>
    public void AddSlot(BodyPart slot) => Slots |= slot;

    /// <summary>Sets whether the item must be a magic weapon.</summary>
    public void SetMagicWeapon(bool magicWeapon) => MagicWeapon = magicWeapon;

    /// <summary>Whether the item passes the rate's rules.</summary>
    public bool Validates(ItemTemplate item) =>
        (_items.Count == 0 || _items.Contains(item.Id))
        && (Slots == BodyPart.None || (item.BodyPart & Slots) != BodyPart.None)
        && (MagicWeapon is null || item.IsMagicWeapon == MagicWeapon);
}

/// <summary>An <c>enchantScrollGroup</c>: the rates of the items a scroll of the group can enchant, in the file's order.</summary>
public sealed class EnchantScrollGroup(int id, IReadOnlyList<EnchantRateItem> rates)
{
    /// <summary>The id the scrolls name.</summary>
    public int Id { get; } = id;

    /// <summary>The rates, in the file's order.</summary>
    public IReadOnlyList<EnchantRateItem> Rates { get; } = rates;

    /// <summary>The first rate the item passes, or null when none does.</summary>
    public EnchantRateItem? RateFor(ItemTemplate item) => Rates.FirstOrDefault(rate => rate.Validates(item));
}
