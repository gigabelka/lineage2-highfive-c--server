#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/targets/AffectScope.java (the affect scopes, in the reference's order) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Skills;

/// <summary>
/// The shape of the area an area skill affects: a single target, a square, a fan, a range, or a group such as the party or the clan.
/// </summary>
public enum AffectScope
{
    ValakasScope,
    DeadPledge,
    Fan,
    None,
    Party,
    PartyPledge,
    Pledge,
    PointBlank,
    Range,
    RingRange,
    SingleTarget,
    Square,
    SquarePb,
    StaticObjectScope,
    WyvernScope,
}

/// <summary>The datapack names of the affect scopes.</summary>
public static class AffectScopes
{
    /// <summary>The datapack names of <see cref="AffectScope"/>, in the reference's order, one for each member.</summary>
    public static readonly DatapackNames<AffectScope> Datapack = new(
    [
        "VALAKAS_SCOPE",
        "DEAD_PLEDGE",
        "FAN",
        "NONE",
        "PARTY",
        "PARTY_PLEDGE",
        "PLEDGE",
        "POINT_BLANK",
        "RANGE",
        "RING_RANGE",
        "SINGLE",
        "SQUARE",
        "SQUARE_PB",
        "STATIC_OBJECT_SCOPE",
        "WYVERN_SCOPE",
    ]);
}
