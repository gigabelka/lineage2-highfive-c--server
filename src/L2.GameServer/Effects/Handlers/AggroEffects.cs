#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/GetAgro.java, TargetMe.java, DeleteHate.java and ConsumeBody.java (the aggro that a skill draws on a monster and its clan, the target that a skill locks on a character, the hate that a skill clears, and the corpse that a skill consumes) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.World;

namespace L2.GameServer.Effects;

/// <summary>
/// The aggro of a skill: a monster that the skill reaches attacks the caster, and so does its clan within its help range, with the hate that the reference gives.
/// The chance is the datapack's, in percent.
/// </summary>
public sealed class GetAgro(EffectTemplate template) : Effect(template)
{
    private readonly int _chance = template.Parameters.GetInt("chance", 100);

    /// <inheritdoc />
    public override bool CalcSuccess(Creature effector, Creature effected, Skill skill) => Rnd.Get(100) < _chance;

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected is not Attackable monster)
        {
            return;
        }

        monster.Ai.SetIntentionAttack(effector);
        foreach (var nearby in WorldRegistry.GetVisibleObjectsInRange<Attackable>(monster, monster.AiParameters.ClanHelpRange))
        {
            if (nearby.IsMovementDisabled || !monster.IsInMyClan(nearby))
            {
                continue;
            }

            nearby.AddDamageHate(effector, 1, 200);
            nearby.Ai.SetIntentionAttack(effector);
            nearby.IsRunning = true;
        }
    }
}

/// <summary>
/// The target lock of a skill: a character the skill reaches has its target locked on the caster while the effect lasts. The port has no target of a
/// character yet, so the lock is kept on the character, and the target is not set.
/// </summary>
public sealed class TargetMe(EffectTemplate template) : Effect(template)
{
    private readonly int _chance = template.Parameters.GetInt("chance", 100);

    /// <inheritdoc />
    public override bool CalcSuccess(Creature effector, Creature effected, Skill skill) => Rnd.Get(100) < _chance;

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected is Playable playable)
        {
            playable.LockedTarget = effector;
        }
    }

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill)
    {
        if (effected is Playable playable)
        {
            playable.LockedTarget = null;
        }
    }
}

/// <summary>
/// The hate that a skill clears: a monster it reaches forgets everything on its hate list, walks as it does at rest, and goes back to watching for a target.
/// </summary>
public sealed class DeleteHate(EffectTemplate template) : Effect(template)
{
    private readonly int _chance = template.Parameters.GetInt("chance", 100);

    /// <inheritdoc />
    public override bool CalcSuccess(Creature effector, Creature effected, Skill skill) => Formulas.CalcProbability(_chance, effector, effected, skill);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected is not Attackable monster)
        {
            return;
        }

        monster.ClearAggroList();
        monster.IsRunning = false;
        monster.Ai.SetIntentionActive();
    }
}

/// <summary>
/// The consumption of a corpse: a skill that names the corpse of a monster removes it. A skill with a start effect removes it when its cast has run, after its
/// hit and cool times; any other removes it at once. The reference scales the time by the caster's attack speed, which the port does not yet.
/// </summary>
public sealed class ConsumeBody(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected is not Attackable corpse || !corpse.IsDead)
        {
            return;
        }

        if (skill.HasEffects(EffectScope.Start))
        {
            var ticks = (skill.HitTime + skill.CoolTime) / GameTimeTaskManager.MillisInTick;
            corpse.ScheduleDecay(corpse.Registry.Clock.GameTicks + ticks);
        }
        else
        {
            corpse.DecayMe();
        }
    }
}
