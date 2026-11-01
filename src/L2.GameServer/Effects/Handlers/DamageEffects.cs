#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/MagicalDamage.java, PhysicalDamage.java, HpDrain.java, FatalBlow.java and DamOverTime.java (the instant magic, physical, drain and blow damage, and the damage over time) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Stats;

namespace L2.GameServer.Effects;

/// <summary>
/// A magic attack: the magic damage of the formulas, with the spiritshots and the magic critical. A break of the target's attack or cast can follow it, and a
/// reflection of the target's vengeance sends the damage back to the caster. A suicide skill kills its caster after it lands.
/// </summary>
public sealed class MagicalDamage(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effector.IsDead)
        {
            return;
        }

        var sps = skill.UseSpiritShot && effector.IsChargedShot(ShotType.SpiritShot);
        var bss = skill.UseSpiritShot && effector.IsChargedShot(ShotType.BlessedSpiritShot);
        var mcrit = Formulas.CalcMCrit(effector.MCriticalHit(effected, skill));
        var shld = Formulas.CalcShldUse(effector, effected, skill);
        var damage = (int)Formulas.CalcMagicDam(effector, effected, skill, shld, sps, bss, mcrit);
        if (damage > 0)
        {
            if (!effected.IsRaid && Formulas.CalcAtkBreak(effected, damage))
            {
                effected.BreakAttack();
                effected.BreakCast();
            }

            if (effected.CalcStat(Stat.VengeanceSkillMagicDamage, 0, effected, skill) > Rnd.Get(100))
            {
                effector.ReduceCurrentHp(damage, effected, skill);
            }
            else
            {
                effected.ReduceCurrentHp(damage, effector, skill);
            }
        }

        if (skill.IsSuicideAttack)
        {
            effector.Die();
        }
    }
}

/// <summary>
/// A physical attack: it misses when the target evades the skill, and it deals the physical damage of the formulas, with the soulshot and a critical when the
/// skill's base critical rate is above zero. A reflection of the target's vengeance can send part of it back. A suicide skill kills its caster after it lands.
/// The fly check of a charge is not ported, because the port has no flying.
/// </summary>
public sealed class PhysicalDamage(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override bool CalcSuccess(Creature effector, Creature effected, Skill skill) => !Formulas.CalcPhysicalSkillEvasion(effector, effected, skill);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effector.IsDead)
        {
            return;
        }

        var ss = skill.UseSoulShot && effector.IsChargedShot(ShotType.SoulShot);
        var shld = Formulas.CalcShldUse(effector, effected, skill);

        // The critical of a physical damage is only affected by the strength, and only when the skill has a critical rate at all.
        var crit = skill.BaseCritRate > 0 && Formulas.CalcCrit(effector, effected, skill);
        var damage = (int)Formulas.CalcPhysDam(effector, effected, skill, shld, crit, ss);
        if (damage > 0)
        {
            effected.ReduceCurrentHp(damage, effector, skill);
            if (Formulas.CalcDamageReflected(effector, effected, skill, crit) is { } reflection)
            {
                for (var hit = 0; hit < reflection.Hits; hit++)
                {
                    effector.ReduceCurrentHp(reflection.Damage, effected, skill);
                }
            }
        }

        if (skill.IsSuicideAttack)
        {
            effector.Die();
        }
    }
}

/// <summary>
/// A drain: a magic attack whose damage, after the caster's CP is used up, is turned into the caster's HP by the power, up to its maximum. It is the damage of
/// a magic attack, and it breaks the target's attack or cast in the same way.
/// </summary>
public sealed class HpDrain(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effector.IsDead || effector.Effects.IsAffectedByAbnormalType(AbnormalType.Invincibility)
            || effector.Effects.IsAffectedByAbnormalType(AbnormalType.AbnormalInvincibility))
        {
            return;
        }

        var sps = skill.UseSpiritShot && effector.IsChargedShot(ShotType.SpiritShot);
        var bss = skill.UseSpiritShot && effector.IsChargedShot(ShotType.BlessedSpiritShot);
        var mcrit = Formulas.CalcMCrit(effector.MCriticalHit(effected, skill));
        var shld = Formulas.CalcShldUse(effector, effected, skill);
        var damage = (int)Formulas.CalcMagicDam(effector, effected, skill, shld, sps, bss, mcrit);

        // The drain comes from what the damage takes past the target's CP, and from its HP once the CP is gone.
        var cp = (int)effected.CurrentCp;
        var hp = (int)effected.CurrentHp;
        double drain;
        if (cp > 0)
        {
            drain = damage < cp ? 0 : damage - cp;
        }
        else if (damage > hp)
        {
            drain = hp;
        }
        else
        {
            drain = damage;
        }

        var hpAdd = _power * drain;
        effector.CurrentHp = Math.Min(effector.CurrentHp + hpAdd, effector.MaxHp);
        if (damage > 0)
        {
            if (!effected.IsRaid && Formulas.CalcAtkBreak(effected, damage))
            {
                effected.BreakAttack();
                effected.BreakCast();
            }

            effected.ReduceCurrentHp(damage, effector, skill);
        }
    }
}

/// <summary>
/// A blow: a physical attack that succeeds only when the target evades nothing and the blow rolls. Its damage is the blow damage of the formulas, doubled on a
/// critical, and a reflection is always a critical one.
/// </summary>
public sealed class FatalBlow(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override bool CalcSuccess(Creature effector, Creature effected, Skill skill) =>
        !Formulas.CalcPhysicalSkillEvasion(effector, effected, skill) && Formulas.CalcBlowSuccess(effector, effected, skill);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effector.IsDead)
        {
            return;
        }

        var ss = skill.UseSoulShot && effector.IsChargedShot(ShotType.SoulShot);
        var shld = Formulas.CalcShldUse(effector, effected, skill);
        var damage = Formulas.CalcBlowDamage(effector, effected, skill, shld, ss);
        var crit = Formulas.CalcCrit(effector, effected, skill);
        if (crit)
        {
            damage *= 2;
        }

        effected.ReduceCurrentHp(damage, effector, skill);
        if (!effected.IsRaid && Formulas.CalcAtkBreak(effected, damage))
        {
            effected.BreakAttack();
            effected.BreakCast();
        }

        if (Formulas.CalcDamageReflected(effector, effected, skill, crit: true) is { } reflection)
        {
            for (var hit = 0; hit < reflection.Hits; hit++)
            {
                effector.ReduceCurrentHp(reflection.Damage, effected, skill);
            }
        }
    }
}

/// <summary>
/// A damage over time: each tick takes the power, times the ticks of the effect, from the target's HP. A skill that is a toggle ends when the HP runs out, and
/// the other skills stop short of killing, unless the datapack says the damage may kill.
/// </summary>
public sealed class DamOverTime(EffectTemplate template) : Effect(template)
{
    private readonly bool _canKill = template.Parameters.GetBool("canKill", false);
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override bool OnActionTime(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return false;
        }

        var damage = _power * TicksMultiplier(effected);
        if (damage >= effected.CurrentHp - 1)
        {
            if (skill.IsToggle)
            {
                return false;
            }

            // A damage that may not kill leaves the target one point of HP, and one at one point is left alone.
            if (!_canKill)
            {
                if (effected.CurrentHp <= 1)
                {
                    return skill.IsToggle;
                }

                damage = effected.CurrentHp - 1;
            }
        }

        effected.ReduceCurrentHp(damage, effector, skill);
        return skill.IsToggle;
    }
}
