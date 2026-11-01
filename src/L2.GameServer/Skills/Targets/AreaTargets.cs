#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/targets/Area.java, AreaFriendly.java, Aura.java, AuraFriendly.java, BehindArea.java, BehindAura.java, FrontArea.java, FrontAura.java and Ground.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Effects;
using L2.GameServer.Stats;
using L2.GameServer.World;

namespace L2.GameServer.Skills.Targets;

/// <summary>
/// The shared steps of the area handlers. An area skill with a cast range is centred on the target, and one with none on the caster. The objects are the
/// attackable and playable creatures around the centre, within the affect range, that pass the shape the handler names and the offensive check.
/// </summary>
internal static class AreaSearch
{
    /// <summary>
    /// Whether the target can be the centre of an area skill. The reference requires a target in every case: a living creature other than the caster
    /// when the skill has a cast range, which is attackable or playable.
    /// </summary>
    public static bool IsCentre(Creature caster, Creature? target, Skill skill) =>
        target is not null && !((target == caster || target.IsDead) && skill.CastRange >= 0) && (target.IsAttackable || target.IsPlayable);

    /// <summary>Adds the objects around the origin to the targets, in the order the surroundings of the caster give them.</summary>
    public static void AddAround(SkillTargetRequest request, WorldObject origin, List<WorldObject> targets, Func<Creature, bool> inShape)
    {
        var (skill, caster, _, _, _) = request;
        var maxTargets = skill.RollAffectLimit();
        foreach (var obj in WorldRegistry.GetVisibleObjects<Creature>(caster))
        {
            if (!(obj.IsAttackable || obj.IsPlayable) || obj == origin || !WorldRange.IsInRange(skill.AffectRange, origin, obj) || !inShape(obj))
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
    }
}

/// <summary>The creatures within the affect range of the target, or of the caster for a skill with no cast range.</summary>
internal sealed class AreaTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Area;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        if (request.Target is not { } target || !AreaSearch.IsCentre(caster, target, skill))
        {
            return [];
        }

        var targets = new List<WorldObject>();
        WorldObject origin = caster;
        if (skill.CastRange >= 0)
        {
            if (!TargetRules.CheckForAreaOffensiveSkills(caster, target, skill, TargetRules.InArena))
            {
                return [];
            }

            if (onlyFirst)
            {
                return [target];
            }

            targets.Add(target);
            origin = target;
        }

        AreaSearch.AddAround(request, origin, targets, _ => true);
        return targets;
    }
}

/// <summary>The creatures of the area that face the caster's back, in the reference's rule that the target is behind the caster.</summary>
internal sealed class BehindAreaTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.BehindArea;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        if (request.Target is not { } target || !AreaSearch.IsCentre(caster, target, skill))
        {
            return [];
        }

        var targets = new List<WorldObject>();
        WorldObject origin = caster;
        if (skill.CastRange >= 0)
        {
            if (!TargetRules.CheckForAreaOffensiveSkills(caster, target, skill, TargetRules.InArena))
            {
                return [];
            }

            if (onlyFirst)
            {
                return [target];
            }

            targets.Add(target);
            origin = target;
        }

        AreaSearch.AddAround(request, origin, targets, obj => obj.IsBehind(caster));
        return targets;
    }
}

/// <summary>
/// The creatures of the area that are in front of the caster. The caster turns to face the origin of the area before it looks, as the reference does.
/// </summary>
internal sealed class FrontAreaTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.FrontArea;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        if (request.Target is not { } target || !AreaSearch.IsCentre(caster, target, skill))
        {
            return [];
        }

        var targets = new List<WorldObject>();
        WorldObject origin = caster;
        if (skill.CastRange >= 0)
        {
            if (!TargetRules.CheckForAreaOffensiveSkills(caster, target, skill, TargetRules.InArena))
            {
                return [];
            }

            if (onlyFirst)
            {
                return [target];
            }

            targets.Add(target);
            origin = target;
        }

        if (caster != origin)
        {
            caster.SetHeading(Geometry.HeadingFrom(caster.X, caster.Y, origin.X, origin.Y));
        }

        AreaSearch.AddAround(request, origin, targets, obj => obj.IsInFrontOf(caster));
        return targets;
    }
}

/// <summary>
/// The players that a player caster may help: the caster's party and clan and the players with no karma, around the target or the caster. A monster
/// is never friendly, and the caster and the target are the centre, not the targets, as the reference has it.
/// </summary>
internal sealed class AreaFriendlyTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.AreaFriendly;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        var targets = new List<WorldObject>();

        // The reference reads the caster's player, which a monster does not have, and a monster then reaches nothing.
        if (TargetRules.PlayerOf(caster) is not { } player)
        {
            return targets;
        }

        var target = request.Target;
        if (!IsFriendly(player, target) && skill.CastRange >= 0)
        {
            return targets;
        }

        if (onlyFirst)
        {
            return target is null ? targets : [target];
        }

        if (target is null)
        {
            return targets;
        }

        targets.Add(target);
        var maxTargets = skill.RollAffectLimit();
        foreach (var obj in WorldRegistry.GetVisibleObjectsInRange<Creature>(target, skill.AffectRange))
        {
            if (obj == caster || !IsFriendly(player, obj))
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

    /// <summary>The reference's checkTarget for an area of friends: a living player, not a monster, that is the player, its party mate or its clan mate, or has no karma.</summary>
    private static bool IsFriendly(Player player, Creature? target)
    {
        if (target is null || target.IsDead || target.IsNpc)
        {
            return false;
        }

        if (target is not Playable)
        {
            return true;
        }

        var targetPlayer = TargetRules.PlayerOf(target);
        if (targetPlayer is null || player == targetPlayer)
        {
            return true;
        }

        if (TargetRules.IsInPartyWith(player, target) || TargetRules.IsInClanWith(player, target))
        {
            return true;
        }

        return targetPlayer.Karma <= 0;
    }
}

/// <summary>Every attackable or playable creature within the affect range of the caster, up to the affect limit, that the offensive check admits.</summary>
internal sealed class AuraTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Aura;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        var targets = new List<WorldObject>();
        foreach (var obj in WorldRegistry.GetVisibleObjectsInRange<Creature>(caster, skill.AffectRange))
        {
            if (!(obj.IsAttackable || obj.IsPlayable))
            {
                continue;
            }

            if (!TargetRules.CheckForAreaOffensiveSkills(caster, obj, skill, TargetRules.InArena))
            {
                continue;
            }

            // A playable caster does not reach a monster with a skill that is not harmful.
            if (caster.IsPlayable && obj.IsAttackable && !skill.HasNegativeEffect)
            {
                continue;
            }

            targets.Add(obj);
            if (onlyFirst)
            {
                return targets;
            }
        }

        return targets;
    }
}

/// <summary>
/// The creatures around the caster's player that a player may help, as the reference's aura of friends: the caster's party and clan, and the players with
/// no karma. The aura is centred on the player the caster acts for, so a summon's aura is its owner's, and the request's first-only flag is ignored, as the
/// reference ignores it.
/// </summary>
internal sealed class AuraFriendlyTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.AuraFriendly;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, _, _, _) = request;
        var targets = new List<WorldObject>();
        if (TargetRules.PlayerOf(caster) is not { } player)
        {
            return targets;
        }

        var maxTargets = skill.RollAffectLimit();
        foreach (var obj in WorldRegistry.GetVisibleObjects<Creature>(player))
        {
            if (obj == caster || !IsFriendly(player, obj))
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

    /// <summary>The reference's checkTarget for an aura of friends: a living creature that is not a monster and that is not a danger to the player.</summary>
    private static bool IsFriendly(Player player, Creature target)
    {
        if (target.IsDead || target.IsAttackable)
        {
            return false;
        }

        if (target is not Playable)
        {
            return true;
        }

        if (TargetRules.IsInPartyWith(player, target) || TargetRules.IsInClanWith(player, target))
        {
            return true;
        }

        var targetPlayer = TargetRules.PlayerOf(target);
        return targetPlayer is null || targetPlayer.Karma <= 0;
    }
}

/// <summary>The creatures within the affect range of the caster that stand behind it, up to the affect limit.</summary>
internal sealed class BehindAuraTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.BehindAura;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        var targets = new List<WorldObject>();
        var maxTargets = skill.RollAffectLimit();
        foreach (var obj in WorldRegistry.GetVisibleObjectsInRange<Creature>(caster, skill.AffectRange))
        {
            if (!(obj.IsAttackable || obj.IsPlayable) || !obj.IsBehind(caster))
            {
                continue;
            }

            if (!TargetRules.CheckForAreaOffensiveSkills(caster, obj, skill, TargetRules.InArena))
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

/// <summary>The creatures within the affect range of the caster that stand in front of it, up to the affect limit.</summary>
internal sealed class FrontAuraTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.FrontAura;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        var targets = new List<WorldObject>();
        var maxTargets = skill.RollAffectLimit();
        foreach (var obj in WorldRegistry.GetVisibleObjectsInRange<Creature>(caster, skill.AffectRange))
        {
            if (!(obj.IsAttackable || obj.IsPlayable) || !obj.IsInFrontOf(caster))
            {
                continue;
            }

            if (!TargetRules.CheckForAreaOffensiveSkills(caster, obj, skill, TargetRules.InArena))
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
/// The creatures within the affect range of the point a ground skill is cast at, and the caster when none is in it and the skill summons an NPC. A ground
/// skill needs that point; the reference reads it from the caster, and the port takes it as an argument.
/// </summary>
internal sealed class GroundTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Ground;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, _, _, _) = request;
        if (request.GroundPoint is not { } point)
        {
            throw new ArgumentException("A ground skill is cast at a point, and the request gives none.", nameof(request));
        }

        var targets = new List<WorldObject>();
        var maxTargets = skill.RollAffectLimit();
        foreach (var character in WorldRegistry.GetVisibleObjects<Creature>(caster))
        {
            if (!IsInsideRadius2D(character, point, skill.AffectRange))
            {
                continue;
            }

            if (!TargetRules.CheckForAreaOffensiveSkills(caster, character, skill, TargetRules.InArena))
            {
                continue;
            }

            targets.Add(character);
            if (maxTargets > 0 && targets.Count >= maxTargets)
            {
                break;
            }
        }

        if (targets.Count == 0 && skill.HasEffectType(EffectType.SummonNpc))
        {
            targets.Add(caster);
        }

        return targets;
    }

    /// <summary>The reference's isInsideRadius2D: the distance on the ground is less than the radius.</summary>
    private static bool IsInsideRadius2D(WorldObject obj, Location point, int radius)
    {
        var dx = (double)(obj.X - point.X);
        var dy = (double)(obj.Y - point.Y);
        return Math.Sqrt((dx * dx) + (dy * dy)) < radius;
    }
}
