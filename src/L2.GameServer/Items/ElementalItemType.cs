#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/enums/ElementalItemType.java (the five kinds of elemental item and the highest
// attribute level each one gives) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Items;

/// <summary>
/// The kind of an elemental item of <c>ElementalAttributeData.xml</c>: a stone, a rough ore, a crystal, a jewel or an energy. The kind decides the highest
/// attribute level the item raises an item to, and the chance the attribute is bestowed with.
/// </summary>
public enum ElementalItemType
{
    Stone,
    RoughOre,
    Crystal,
    Jewel,
    Energy,
}

/// <summary>The kind of an elemental item and its highest attribute level, as the reference's enumeration holds them.</summary>
public static class ElementalItemTypes
{
    /// <summary>The highest attribute level the kind raises an item to, as the reference's <c>getMaxLevel</c> returns it.</summary>
    public static int MaxLevel(this ElementalItemType type) => type switch
    {
        ElementalItemType.Stone or ElementalItemType.RoughOre => 3,
        ElementalItemType.Crystal => 6,
        ElementalItemType.Jewel => 9,
        ElementalItemType.Energy => 12,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    /// <summary>The kind the datapack names, such as <c>ROUGH_ORE</c>.</summary>
    /// <exception cref="InvalidDataException">The name is not one of the five kinds.</exception>
    public static ElementalItemType Parse(string name) => name switch
    {
        "STONE" => ElementalItemType.Stone,
        "ROUGH_ORE" => ElementalItemType.RoughOre,
        "CRYSTAL" => ElementalItemType.Crystal,
        "JEWEL" => ElementalItemType.Jewel,
        "ENERGY" => ElementalItemType.Energy,
        _ => throw new InvalidDataException($"'{name}' is not an elemental item type."),
    };
}
