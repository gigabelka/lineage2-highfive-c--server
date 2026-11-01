#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/type/CrystalType.java (the crystal grades, and the level each one counts for the expertise penalty) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Items;

/// <summary>
/// The crystal grade of an item, from the datapack's <c>crystal_type</c>. The level is the reference's: the expertise penalty compares it with the
/// expertise skill, and an item of a grade above the character's expertise is penalised. <c>S80</c> and <c>S84</c> are variants of the S grade and count as S.
/// </summary>
public enum ItemGrade
{
    None = 0,
    D = 1,
    C = 2,
    B = 3,
    A = 4,
    S = 5,
}

/// <summary>Reads the grade of the datapack's <c>crystal_type</c> values.</summary>
public static class ItemGrades
{
    /// <summary>The grade the datapack names, or <see cref="ItemGrade.None"/> for a name the port does not know, such as an absent attribute.</summary>
    public static ItemGrade Parse(string? crystalType) => crystalType?.ToUpperInvariant() switch
    {
        "D" => ItemGrade.D,
        "C" => ItemGrade.C,
        "B" => ItemGrade.B,
        "A" => ItemGrade.A,
        "S" or "S80" or "S84" => ItemGrade.S,
        _ => ItemGrade.None,
    };
}
