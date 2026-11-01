#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/holders/CharacterInfoHolder.java (the fields the selection screen and the selection use) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Data;

namespace L2.GameServer.Characters;

/// <summary>
/// The part of a character's row that the selection screen, the selection and the deletion use. The stored row has more columns, which the
/// milestones that use them read. <see cref="Paperdoll"/> maps each paperdoll slot to the item id worn in it.
/// </summary>
public sealed record CharacterRecord
{
    public required int ObjectId { get; init; }

    public required string Name { get; init; }

    public required string AccountName { get; init; }

    public required Race Race { get; init; }

    /// <summary>The class the character plays now. A character that has changed class keeps its base class in <see cref="BaseClassId"/>.</summary>
    public required int ClassId { get; init; }

    public required int BaseClassId { get; init; }

    /// <summary>0 for a male character, 1 for a female one, as the client reads it.</summary>
    public required int Sex { get; init; }

    public required int Face { get; init; }

    public required int HairStyle { get; init; }

    public required int HairColor { get; init; }

    public required int Level { get; init; }

    public required long Exp { get; init; }

    public required long Sp { get; init; }

    public required int VitalityPoints { get; init; }

    public required int MaxHp { get; init; }

    public required double CurrentHp { get; init; }

    public required int MaxMp { get; init; }

    public required double CurrentMp { get; init; }

    public required int MaxCp { get; init; }

    public required double CurrentCp { get; init; }

    public required int Karma { get; init; }

    public required int PkKills { get; init; }

    public required int PvpKills { get; init; }

    public required int ClanId { get; init; }

    public required int X { get; init; }

    public required int Y { get; init; }

    public required int Z { get; init; }

    /// <summary>A negative level marks a banned character, as in the reference.</summary>
    public required int AccessLevel { get; init; }

    /// <summary>The time, in milliseconds since the epoch, at which the character is removed. 0 when no deletion is pending.</summary>
    public required long DeleteTime { get; init; }

    /// <summary>The time, in milliseconds since the epoch, at which the character last logged in.</summary>
    public required long LastAccess { get; init; }

    public required string Title { get; init; }

    /// <summary>Whether the character is noble.</summary>
    public bool IsNoble { get; init; }

    /// <summary>The enchant level of the weapon in the right hand, or 0 when none is worn.</summary>
    public required int WeaponEnchant { get; init; }

    public required IReadOnlyDictionary<int, int> Paperdoll { get; init; }
}
