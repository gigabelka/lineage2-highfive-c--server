#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/targets/Pet.java, Servitor.java, Summon.java, OwnerPet.java, EnemySummon.java and AreaSummon.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Skills.Targets;

/// <summary>The pet of a player. A player with no pet reaches nothing. Pets come with M10b.</summary>
internal sealed class PetTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Pet;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        if (request.Caster is Player { Summon: { IsPet: true } pet })
        {
            return [pet];
        }

        return [];
    }
}

/// <summary>The servitor of a player. A player with no servitor reaches nothing. Servitors come with M10a.</summary>
internal sealed class ServitorTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Servitor;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        if (request.Caster is Player { Summon: { IsServitor: true } servitor })
        {
            return [servitor];
        }

        return [];
    }
}

/// <summary>The summon of a player, whichever kind it is. A player with no summon reaches nothing.</summary>
internal sealed class SummonTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Summon;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        if (request.Caster is Player { Summon: { } summon })
        {
            return [summon];
        }

        return [];
    }
}

/// <summary>The owner of a summon that is alive, reached by the summon's skill.</summary>
internal sealed class OwnerPetTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.OwnerPet;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        if (request.Caster is Summon summon && !summon.Owner.IsDead)
        {
            return [summon.Owner];
        }

        return [];
    }
}

/// <summary>
/// The summon of another player that the caster may attack. The reference also lets a summon be hit in a PVP zone or in a duel; the PvP flag comes with
/// O1, so only the karma of the owner counts here.
/// </summary>
internal sealed class EnemySummonTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.EnemySummon;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        if (request.Target is Summon targetSummon && request.Caster is Player player && player.Summon != targetSummon && !targetSummon.IsDead && targetSummon.Owner.Karma > 0)
        {
            return [targetSummon];
        }

        return [];
    }
}

/// <summary>
/// The living creatures around the caster's servitor, within the affect range of the servitor, up to the affect limit. The servitor itself is the only
/// target when the request asks for the first.
/// </summary>
internal sealed class AreaSummonTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.AreaSummon;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        if (caster is not Player { Summon: { IsServitor: true, IsDead: false } servitor })
        {
            return [];
        }

        if (onlyFirst)
        {
            return [servitor];
        }

        var targets = new List<WorldObject>();
        var maxTargets = skill.RollAffectLimit();
        foreach (var obj in WorldRegistry.GetVisibleObjectsInRange<Creature>(servitor, skill.AffectRange))
        {
            if (obj == caster || !(obj.IsAttackable || obj.IsPlayable))
            {
                continue;
            }

            if (!TargetRules.CheckForAreaOffensiveSkills(caster, obj, skill, TargetRules.InArena))
            {
                continue;
            }

            if (maxTargets > 0 && targets.Count >= maxTargets)
            {
                break;
            }

            targets.Add(obj);
        }

        return targets;
    }
}
