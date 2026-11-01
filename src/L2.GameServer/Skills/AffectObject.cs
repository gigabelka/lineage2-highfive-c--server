#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/targets/AffectObject.java (the affect objects, in the reference's order) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Skills;

/// <summary>
/// The kind of creature an area skill affects within its scope: any, friends, enemies, clan members, or the dead.
/// </summary>
public enum AffectObject
{
    All,
    Clan,
    Friend,
    HiddenPlace,
    Invisible,
    Noe,
    NotFriend,
    ObjectDeadNpcBody,
    UndeadRealEnemy,
    WyvernObject,
}

/// <summary>The datapack names of the affect objects.</summary>
public static class AffectObjects
{
    /// <summary>The datapack names of <see cref="AffectObject"/>, in the reference's order, one for each member.</summary>
    public static readonly DatapackNames<AffectObject> Datapack = new(
    [
        "ALL",
        "CLAN",
        "FRIEND",
        "HIDDEN_PLACE",
        "INVISIBLE",
        "NOE",
        "NOT_FRIEND",
        "OBJECT_DEAD_NPC_BODY",
        "UNDEAD_REAL_ENEMY",
        "WYVERN_OBJECT",
    ]);
}
