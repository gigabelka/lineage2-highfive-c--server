#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/holders/Elementals.java (an elemental attribute of an item and its stat function,
// the bonus of a stone, and the element numbers and tables of the attribute enchant) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Stats;

namespace L2.GameServer.Items;

/// <summary>
/// One elemental attribute of an item: an element and its value. While the item is worn the value is added to the character as the element's power (a
/// weapon) or its resistance (an armour), owned by the attribute itself so that it comes off with the item or with a change of value.
/// </summary>
public sealed class Elemental(int element, int value)
{
    /// <summary>The order the reference gives the element's function: before the additions and the multipliers of the later orders.</summary>
    private const int Order = 0x40;

    private bool _active;

    /// <summary>The element, one of <see cref="Elements"/>.</summary>
    public int Element { get; } = element;

    /// <summary>The attribute's value: the level's power or resistance.</summary>
    public int Value { get; set; } = value;

    /// <summary>Whether the attribute's function is on the character now.</summary>
    public bool IsActive => _active;

    /// <summary>
    /// Adds the attribute's value to the character, as a power for a weapon and a resistance for an armour. An attribute that is applied already is not
    /// applied twice, as the reference's <c>ElementalStatBonus</c> does not apply twice.
    /// </summary>
    public void ApplyBonus(Player player, bool isArmor)
    {
        if (_active)
        {
            return;
        }

        var stat = isArmor ? Elementals.ResistanceStat(Element) : Elementals.PowerStat(Element);
        player.Stats.AddFunc(new AddFunc(stat, Order, this, Value, null));
        _active = true;
    }

    /// <summary>Takes the attribute's value off the character. An attribute that is not applied removes nothing.</summary>
    public void RemoveBonus(Player player)
    {
        if (!_active)
        {
            return;
        }

        player.Stats.RemoveOwner(this);
        _active = false;
    }

    /// <summary>Applies the attribute again with its new value, after the attribute enchant changed it.</summary>
    public void UpdateBonus(Player player, bool isArmor)
    {
        RemoveBonus(player);
        ApplyBonus(player, isArmor);
    }

    public override string ToString() => $"{Elementals.GetElementName(Element)} +{Value}";
}

/// <summary>
/// The element numbers, the bonuses of the attribute enchant and the levels each kind of stone reaches, as the reference's <c>Elementals</c> holds them.
/// The six elements themselves are <see cref="Elements"/>, which the combat formulas of M5 already use.
/// </summary>
public static class Elementals
{
    /// <summary>The power a weapon gains when its first attribute is bestowed.</summary>
    public const int FirstWeaponBonus = 20;

    /// <summary>The power a weapon gains for each later attribute of the same element.</summary>
    public const int NextWeaponBonus = 5;

    /// <summary>The resistance an armour gains for each attribute.</summary>
    public const int ArmorBonus = 6;

    /// <summary>The highest value a weapon reaches at each level of a stone, as the reference's <c>WEAPON_VALUES</c> table has it.</summary>
    public static readonly int[] WeaponValues =
    [
        0, 25, 75, 150, 175, 225, 300, 325, 375, 450, 475, 525, 600, int.MaxValue,
    ];

    /// <summary>The highest value an armour reaches at each level of a stone, as the reference's <c>ARMOR_VALUES</c> table has it.</summary>
    public static readonly int[] ArmorValues =
    [
        0, 12, 30, 60, 72, 90, 120, 132, 150, 180, 192, 210, 240, int.MaxValue,
    ];

    /// <summary>The element opposite to one: fire and water, wind and earth, holy and dark, as the reference pairs them.</summary>
    public static int GetOppositeElement(int element) => element % 2 == 0 ? element + 1 : element - 1;

    /// <summary>The name the reference's messages give an element.</summary>
    public static string GetElementName(int element) => element switch
    {
        Elements.Fire => "Fire",
        Elements.Water => "Water",
        Elements.Wind => "Wind",
        Elements.Earth => "Earth",
        Elements.Dark => "Dark",
        Elements.Holy => "Holy",
        _ => "None",
    };

    /// <summary>The statistic an element's power is held in, for a weapon's attack.</summary>
    public static Stat PowerStat(int element) => element switch
    {
        Elements.Fire => Stat.FirePower,
        Elements.Water => Stat.WaterPower,
        Elements.Wind => Stat.WindPower,
        Elements.Earth => Stat.EarthPower,
        Elements.Holy => Stat.HolyPower,
        Elements.Dark => Stat.DarkPower,
        _ => throw new ArgumentOutOfRangeException(nameof(element), element, "An element outside the six has no power."),
    };

    /// <summary>The statistic an element's resistance is held in, for an armour's defence.</summary>
    public static Stat ResistanceStat(int element) => element switch
    {
        Elements.Fire => Stat.FireRes,
        Elements.Water => Stat.WaterRes,
        Elements.Wind => Stat.WindRes,
        Elements.Earth => Stat.EarthRes,
        Elements.Holy => Stat.HolyRes,
        Elements.Dark => Stat.DarkRes,
        _ => throw new ArgumentOutOfRangeException(nameof(element), element, "An element outside the six has no resistance."),
    };

    /// <summary>The element the datapack names in <c>ElementalAttributeData.xml</c>, or -1 for a name that is not one of the six.</summary>
    public static int ElementOf(string name) => name.ToUpperInvariant() switch
    {
        "FIRE" => Elements.Fire,
        "WATER" => Elements.Water,
        "WIND" => Elements.Wind,
        "EARTH" => Elements.Earth,
        "HOLY" => Elements.Holy,
        "DARK" => Elements.Dark,
        _ => Elements.None,
    };
}
