#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/targets/CorpseMob.java, AuraCorpseMob.java, AreaCorpseMob.java and PcBody.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Skills.Targets;

/// <summary>
/// A dead monster that the skill is given. The reference also refuses a corpse that is too old for an HP-draining skill; the decay timer that tells it
/// comes with M7, so the check is not here yet.
/// </summary>
internal sealed class CorpseMobTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.CorpseMob;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        if (request.Target is { IsDead: true } target && target.IsAttackable)
        {
            return [target];
        }

        return [];
    }
}

/// <summary>The dead monsters within the affect range of the caster, up to the affect limit.</summary>
internal sealed class AuraCorpseMobTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.AuraCorpseMob;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        var targets = new List<WorldObject>();
        var maxTargets = skill.RollAffectLimit();
        foreach (var obj in WorldRegistry.GetVisibleObjectsInRange<Attackable>(caster, skill.AffectRange))
        {
            if (!obj.IsDead)
            {
                continue;
            }

            targets.Add(obj);
            if (onlyFirst)
            {
                return targets;
            }

            if (maxTargets > 0 && targets.Count >= maxTargets)
            {
                break;
            }
        }

        return targets;
    }
}

/// <summary>
/// The dead monster that the skill is given, and the monsters and players within the affect range of that corpse that can be hit. The area is measured
/// from the corpse, not from the caster.
/// </summary>
internal sealed class AreaCorpseMobTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.AreaCorpseMob;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        var target = request.Target;
        var targets = new List<WorldObject>();
        if (target is null || !target.IsAttackable || !target.IsDead)
        {
            return targets;
        }

        targets.Add(target);
        if (onlyFirst)
        {
            return targets;
        }

        foreach (var obj in WorldRegistry.GetVisibleObjects<Creature>(caster))
        {
            if (!(obj.IsAttackable || obj.IsPlayable) || !WorldRange.IsInRange(skill.AffectRange, target, obj))
            {
                continue;
            }

            if (TargetRules.CheckForAreaOffensiveSkills(caster, obj, skill, TargetRules.InArena))
            {
                targets.Add(obj);
            }
        }

        return targets;
    }
}

/// <summary>
/// A dead player or a dead pet, which a player caster may resurrect. The reference also refuses a resurrection in a siege battlefield and for a festival
/// participant; neither is ported.
/// </summary>
internal sealed class PcBodyTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.PcBody;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        if (request.Target is { IsDead: true } target && request.Caster is Player && (target is Player || target.IsPet))
        {
            return [target];
        }

        return [];
    }
}
