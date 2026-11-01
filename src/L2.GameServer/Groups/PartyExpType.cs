#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/groups/PartyExpType.java (the cutoff of the experience of a party) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Groups;

/// <summary>
/// How the experience of a kill is cut off for a member who is far below the top level of the party. The method is read from
/// <c>PartyXpCutoffMethod</c> and applied by <see cref="PartyRewards"/>.
/// </summary>
public enum PartyExpType
{
    /// <summary>No cutoff: every member in range of the kill shares it.</summary>
    None,

    /// <summary>A member whose squared level is below the mean of the squared levels divided by the square of the party size is cut off.</summary>
    Auto,

    /// <summary>A member whose level is more than <c>PartyXpCutoffLevel</c> below the top level is cut off.</summary>
    Level,

    /// <summary>A member whose squared level is below <c>PartyXpCutoffPercent</c> of the sum of the squared levels is cut off.</summary>
    Percentage,

    /// <summary>
    /// Each level gap of <c>PartyXpCutoffGaps</c> gives its share in per cent (<c>PartyXpCutoffGapPercent</c>). A member whose gap is in no
    /// listed gap gets nothing.
    /// </summary>
    HighFive,
}
