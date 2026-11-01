#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/handler/ITargetTypeHandler.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Skills.Targets;

/// <summary>
/// What a target handler is asked: the skill, the caster, whether the first target is enough, the creature the caster targets, and the point a
/// ground skill is cast at. The reference reads the last two from the caster; the port takes them as arguments.
/// </summary>
public readonly record struct SkillTargetRequest(Skill Skill, Creature Caster, bool OnlyFirst, Creature? Target, Location? GroundPoint = null);

/// <summary>Selects the objects that a skill reaches, for one target type.</summary>
public interface ITargetTypeHandler
{
    /// <summary>The target type the handler serves.</summary>
    TargetType TargetType { get; }

    /// <summary>
    /// The objects the skill reaches, in the order the reference lists them. The list is empty when nothing qualifies, and holds at most one object when the
    /// request asks for the first only.
    /// </summary>
    IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request);
}
