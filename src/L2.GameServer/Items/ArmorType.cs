#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/type/ArmorType.java (the classes of armour) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Items;

/// <summary>The class of an armour: light, heavy, magic, sigil, or a shield. The order is the reference's.</summary>
public enum ArmorType
{
    None,
    Light,
    Heavy,
    Magic,
    Sigil,
    Shield,
}

/// <summary>Reads the datapack's <c>armor_type</c> values.</summary>
public static class ArmorTypes
{
    /// <summary>The class the datapack names; an absent or unknown name is <see cref="ArmorType.None"/>.</summary>
    public static ArmorType Parse(string? armorType) => armorType?.ToUpperInvariant() switch
    {
        "LIGHT" => ArmorType.Light,
        "HEAVY" => ArmorType.Heavy,
        "MAGIC" => ArmorType.Magic,
        "SIGIL" => ArmorType.Sigil,
        "SHIELD" => ArmorType.Shield,
        _ => ArmorType.None,
    };
}
