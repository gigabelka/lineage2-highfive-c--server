#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/ZoneId.java (the flags a creature holds while it is inside a zone) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Zones;

/// <summary>
/// A flag a creature holds while it is inside a zone of a given kind. The order is the reference's, and a creature keeps one counter for each flag, so two
/// zones that set the same flag do not clear it when the first one is left.
/// </summary>
public enum ZoneId
{
    Pvp,
    Peace,
    Siege,
    MotherTree,
    ClanHall,
    Landing,
    NoLanding,
    Water,
    Jail,
    MonsterTrack,
    Castle,
    Swamp,
    NoSummonFriend,
    Fort,
    NoStore,
    NoPvp,
    Town,
    Script,
    Hq,
    DangerArea,
    Altered,
    NoBookmark,
    NoItemDrop,
    NoRestart,
}
