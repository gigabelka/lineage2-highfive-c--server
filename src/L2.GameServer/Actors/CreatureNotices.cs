#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/events/holders/actor/creature/OnCreatureDamageDealt.java, OnCreatureDamageReceived.java, OnCreatureAttackAvoid.java and OnCreatureSkillUse.java (the notices that the listeners of a creature receive) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Skills;
using L2.GameServer.Stats;

namespace L2.GameServer.Actors;

/// <summary>
/// The damage of a physical attack that landed. The reference notifies an attack's damage only, not the damage of a skill's effects, so the port raises
/// a notice for an attack alone and <see cref="Skill"/> is null in it. The damage-over-time flag is kept for the listeners that check it.
/// </summary>
public sealed record DamageNotice(Creature Attacker, Creature Target, double Damage, IFormulaSkill? Skill, bool Critical, bool DamageOverTime);

/// <summary>An attack that the target avoided. The reference raises it for a miss of a physical attack only.</summary>
public sealed record AttackAvoidNotice(Creature Attacker, Creature Target, bool DamageOverTime);

/// <summary>A skill that a creature starts to use, after its checks pass and before its cast starts.</summary>
public sealed record SkillUseNotice(Creature Caster, Skill Skill, Creature? Target);

/// <summary>
/// A creature that died. The killer is the creature whose damage killed it, or null when the death had no attacker. The reference's death holder carries
/// the same two creatures.
/// </summary>
public sealed record DeathNotice(Creature? Killer, Creature Target);
