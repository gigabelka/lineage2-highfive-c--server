#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/MagicalDamage.java, PhysicalDamage.java, HpDrain.java, FatalBlow.java, DamOverTime.java, DamOverTimePercent.java, MagicalSoulDamage.java, PhysicalSoulDamage.java, StaticDamage.java, MagicalDamageMp.java, ManaDamOverTime.java, CpDamPercent.java and Lethal.java (the instant magic, physical, drain, blow, soul, static and lethal damage, the damage over time, and the damage of the MP and the CP) (MIT, Copyright (c) 2013 L2jMobius).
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
            Land(effector, effected, skill, damage);
        }

        if (skill.IsSuicideAttack)
        {
            effector.Die();
        }
    }

    /// <summary>
    /// Lands a magic damage on the target: the attack and the cast of the target can break, and a vengeance of the target sends the damage back to the caster.
    /// The soul variant lands its damage the same way.
    /// </summary>
    internal static void Land(Creature effector, Creature effected, Skill skill, int damage)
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
public class DamOverTime(EffectTemplate template) : Effect(template)
{
    private readonly bool _canKill = template.Parameters.GetBool("canKill", false);
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <summary>The damage of one tick, before it is limited by the HP of the target. The power, times the ticks, is the reference's.</summary>
    protected virtual double TickDamage(Creature effected) => _power * TicksMultiplier(effected);

    /// <inheritdoc />
    public override bool OnActionTime(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return false;
        }

        var damage = TickDamage(effected);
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

/// <summary>A damage over time in a share of the target's HP: each tick takes the power's share of the HP the target has, times the ticks of the effect.</summary>
public sealed class DamOverTimePercent(EffectTemplate template) : DamOverTime(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    protected override double TickDamage(Creature effected) => effected.CurrentHp * _power * TicksMultiplier(effected);
}

/// <summary>
/// A magic attack on the MP of the target: the mana damage of the formulas, taken from the MP and never more than the target has. A target that is
/// invulnerable, or that the formulas do not affect with magic, takes none. A damage to the MP stops the effects that end on damage.
/// </summary>
public sealed class MagicalDamageMp(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override bool CalcSuccess(Creature effector, Creature effected, Skill skill) =>
        !effected.IsInvul && Formulas.CalcMagicAffected(effector, effected, skill);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effector.IsDead)
        {
            return;
        }

        var sps = skill.UseSpiritShot && effector.IsChargedShot(ShotType.SpiritShot);
        var bss = skill.UseSpiritShot && effector.IsChargedShot(ShotType.BlessedSpiritShot);
        var shld = Formulas.CalcShldUse(effector, effected, skill);
        var mcrit = Formulas.CalcMCrit(effector.MCriticalHit(effected, skill));
        var damage = Formulas.CalcManaDam(effector, effected, skill, shld, sps, bss, mcrit);
        var mp = damage > effected.CurrentMp ? effected.CurrentMp : damage;
        if (damage > 0)
        {
            effected.Effects.StopEffectsOnDamage(awake: true);
            effected.CurrentMp -= mp;
        }
    }
}

/// <summary>
/// A damage over time to the MP: each tick takes the power, times the ticks of the effect, from the target's MP. A toggle ends when the MP cannot pay a tick,
/// and the other skills take what the MP has left.
/// </summary>
public sealed class ManaDamOverTime(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override bool OnActionTime(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return false;
        }

        var manaDam = _power * TicksMultiplier(effected);
        if (manaDam > effected.CurrentMp && skill.IsToggle)
        {
            return false;
        }

        effected.ReduceCurrentMp(manaDam);
        return skill.IsToggle;
    }
}

/// <summary>A damage of the datapack's fixed amount, which the formulas do not change. A dead caster deals none.</summary>
public sealed class StaticDamage(EffectTemplate template) : Effect(template)
{
    private readonly int _power = template.Parameters.GetInt("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effector.IsDead)
        {
            return;
        }

        effected.ReduceCurrentHp(_power, effector, skill);
    }
}

/// <summary>
/// A damage to the CP of a character, in the power's percentage of the CP it has. A monster's CP is not touched. A break of the target's attack and cast can
/// follow it, unless the target is a raid.
/// </summary>
public sealed class CpDamPercent(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (!effected.IsPlayer)
        {
            return;
        }

        var damage = (int)(effected.CurrentCp * _power / 100);
        if (!effected.IsRaid && Formulas.CalcAtkBreak(effected, damage))
        {
            effected.BreakAttack();
            effected.BreakCast();
        }

        if (damage > 0)
        {
            effected.CurrentCp = Math.Max(effected.CurrentCp - damage, 0);
        }
    }
}

/// <summary>
/// A magic attack that the souls of the caster add to. The reference multiplies its damage by 1 + 0.048 for each charged soul, up to the skill's maximum. The
/// port has no souls, so a caster has none and the multiplier is the reference's value for a caster with none, which is 1. The attack lands as a magic attack
/// does, and a suicide skill does not kill its caster, as the reference's MagicalSoulDamage does not.
/// </summary>
public sealed class MagicalSoulDamage(EffectTemplate template) : Effect(template)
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
            MagicalDamage.Land(effector, effected, skill, damage);
        }
    }
}

/// <summary>
/// A physical attack that the souls of the caster add to. Its damage is the physical damage of the formulas, which do not take the critical, times the souls'
/// multiplier (1 for a caster with no soul, as <see cref="MagicalSoulDamage"/> explains), and a critical doubles it. It is reflected as a physical attack is.
/// It misses when the target evades the skill, and a suicide skill kills its caster after it lands. The fly check of a charge is not ported, as in
/// <see cref="PhysicalDamage"/>.
/// </summary>
public sealed class PhysicalSoulDamage(EffectTemplate template) : Effect(template)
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
        var damage = (int)Formulas.CalcPhysDam(effector, effected, skill, shld, crit: false, ss);
        if (crit)
        {
            damage *= 2;
        }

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
/// A lethal strike: with the datapack's chance it leaves the target at one HP, and a second, smaller chance halves a monster's HP or leaves a character at one
/// CP. The chances are scaled by the attribute and the trait of the skill. The strike does nothing to a target more than six levels above the skill, to one
/// that cannot be lethal (a raid boss), or to an invulnerable one. The reference's access check of the caster is not ported, so every caster may use it.
/// </summary>
public sealed class Lethal(EffectTemplate template) : Effect(template)
{
    private readonly int _fullLethal = template.Parameters.GetInt("fullLethal", 0);
    private readonly int _halfLethal = template.Parameters.GetInt("halfLethal", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (skill.MagicLevel < effected.Level - 6 || !effected.IsLethalable || effected.IsInvul)
        {
            return;
        }

        var chanceMultiplier = Formulas.CalcAttributeBonus(effector, effected, skill)
            * Formulas.CalcGeneralTraitBonus(effector, effected, skill.TraitType, ignoreResistance: false);

        if (Rnd.Get(100) < _fullLethal * chanceMultiplier)
        {
            if (effected.IsPlayer)
            {
                effected.CurrentCp = 1;
                effected.CurrentHp = 1;
            }
            else if (IsMonsterOrSummon(effected))
            {
                effected.CurrentHp = 1;
            }
        }
        else if (Rnd.Get(100) < _halfLethal * chanceMultiplier)
        {
            if (effected.IsPlayer)
            {
                effected.CurrentCp = 1;
            }
            else if (IsMonsterOrSummon(effected))
            {
                effected.CurrentHp *= 0.5;
            }
        }
    }

    /// <summary>A monster or a summon. A guard is not one: the reference's guard is not a monster, so a lethal strike does not reach it.</summary>
    private static bool IsMonsterOrSummon(Creature creature) => creature.IsSummon || creature is Npc { Template.Type: "Monster" };
}
