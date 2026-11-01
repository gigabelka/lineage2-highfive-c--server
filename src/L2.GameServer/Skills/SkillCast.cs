#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Creature.java (the cast interrupt time, and the magic use task that holds the skill, its targets and its end) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Skills;

/// <summary>
/// A cast that started and has not landed: the skill at the level the caster knows, the creature it was cast at, the point of a ground skill, the objects the
/// skill reaches, and the ticks it lands at and until which a damage can break it. The targets are decided when the cast starts, as the reference decides them.
/// </summary>
/// <param name="Skill">The skill being cast.</param>
/// <param name="Target">The creature the cast is aimed at, or null for a skill that reaches none.</param>
/// <param name="GroundPoint">The point a ground skill is cast at, or null.</param>
/// <param name="Targets">The objects the skill reaches.</param>
/// <param name="LandTick">The game tick at which the skill lands.</param>
/// <param name="InterruptTick">The game tick from which the cast can no longer be broken. A damage breaks a cast only before it.</param>
public sealed record SkillCast(Skill Skill, Creature? Target, Location? GroundPoint, IReadOnlyList<WorldObject> Targets, int LandTick, int InterruptTick);
