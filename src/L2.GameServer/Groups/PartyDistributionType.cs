#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/groups/PartyDistributionType.java (the loot rules of a party) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Groups;

/// <summary>
/// The rule by which the loot of a party goes to its members. A spoil is the loot a sweeper takes from a monster; the two rules "including spoil"
/// give it to a member too, and the other two keep it with the sweeper.
/// </summary>
public enum PartyDistributionType
{
    /// <summary>The player who picks up the item or kills the monster keeps it.</summary>
    FindersKeepers,

    /// <summary>A random member in range with room for the item takes it. A spoil stays with the sweeper.</summary>
    Random,

    /// <summary>A random member in range with room for the item takes it, spoil included.</summary>
    RandomIncludingSpoil,

    /// <summary>The members take turns, one item each, in list order. A spoil stays with the sweeper.</summary>
    ByTurn,

    /// <summary>The members take turns, spoil included.</summary>
    ByTurnIncludingSpoil,
}
