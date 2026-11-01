#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/NpcConfig.java (the keys of NPC.ini that the monsters' intelligence and their corpses read) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.AI;

/// <summary>
/// The settings of the monsters: the peace-zone rule of aggro, the distance a monster may drift from its spawn, whether it chases a character that is dead,
/// whether a guard attacks a monster, and how long a corpse stays. They are read from <c>NPC.ini</c>.
/// </summary>
/// <param name="AltMobAgroInPeaceZone">Whether a monster may see a character in a peace zone that is also a no-PvP zone.</param>
/// <param name="MaxDriftRange">The distance, in units, a monster may be from its spawn before it goes back to it.</param>
/// <param name="AttackablesCampPlayerCorpses">Whether a monster keeps attacking a character that is dead.</param>
/// <param name="GuardAttackAggroMob">Whether a guard attacks an aggressive monster within its range.</param>
/// <param name="CorpseSeconds">The time a corpse stays on the ground, in seconds.</param>
public sealed record AiSettings(
    bool AltMobAgroInPeaceZone,
    int MaxDriftRange,
    bool AttackablesCampPlayerCorpses,
    bool GuardAttackAggroMob,
    int CorpseSeconds)
{
    /// <param name="npc"><c>NPC.ini</c>.</param>
    public static AiSettings From(IniConfigReader npc) => new(
        npc.GetBool("AltMobAgroInPeaceZone", true),
        npc.GetInt("MaxDriftRange", 300),
        npc.GetBool("AttackablesCampPlayerCorpses", false),
        npc.GetBool("GuardAttackAggroMob", false),
        npc.GetInt("DefaultCorpseTime", 7));
}
