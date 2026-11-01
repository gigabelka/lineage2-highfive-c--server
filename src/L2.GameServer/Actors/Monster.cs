#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/instance/Monster.java, RaidBoss.java and GrandBoss.java (the monster, and the raid and grand bosses that are monsters with the raid flag) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Data;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>An ordinary monster: a template of type Monster, which fights what attacks it, or what it sees if its template says it is aggressive.</summary>
public class Monster(WorldRegistry registry, int objectId, string name, NpcTemplate template)
    : Attackable(registry, objectId, name, template);

/// <summary>A raid boss: a monster whose template is of type RaidBoss. Its raid flag gives it the raid multipliers of the formulas.</summary>
public sealed class RaidBoss(WorldRegistry registry, int objectId, string name, NpcTemplate template)
    : Monster(registry, objectId, name, template);

/// <summary>A grand boss: a monster whose template is of type GrandBoss. Its raid flag is the same as a raid boss's.</summary>
public sealed class GrandBoss(WorldRegistry registry, int objectId, string name, NpcTemplate template)
    : Monster(registry, objectId, name, template);
