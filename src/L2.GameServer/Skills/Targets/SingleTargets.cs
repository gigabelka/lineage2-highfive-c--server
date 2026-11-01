#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/targets/Self.java, One.java, Holy.java, Unlockable.java and FlagPole.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Skills.Targets;

/// <summary>The caster itself.</summary>
internal sealed class SelfTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Self;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request) => [request.Caster];
}

/// <summary>
/// The creature the caster targets. A dead target reaches nothing, and neither does the caster itself when the skill is harmful to its target.
/// </summary>
internal sealed class OneTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.One;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var target = request.Target;
        if (target is null || target.IsDead || (target == request.Caster && request.Skill.HasNegativeEffect))
        {
            return [];
        }

        return [target];
    }
}

/// <summary>
/// A holy target is an artefact, which is a siege object. The port has none, so no target qualifies.
/// </summary>
internal sealed class HolyTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Holy;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request) => [];
}

/// <summary>
/// A door or a chest, which a skill unlocks. The port has no doors and no chests, so no target qualifies.
/// </summary>
internal sealed class UnlockableTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Unlockable;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request) => [];
}

/// <summary>
/// The flag of a siege, which only a player may use. The flag pole is a siege object and the port has none, so a player reaches the target it names, as
/// the reference lets it.
/// </summary>
internal sealed class FlagPoleTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Flagpole;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        if (request.Caster is not Player || request.Target is null)
        {
            return [];
        }

        return [request.Target];
    }
}
