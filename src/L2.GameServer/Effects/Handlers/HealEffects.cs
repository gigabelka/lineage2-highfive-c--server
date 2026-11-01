#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/Heal.java, CpHeal.java, ManaHeal.java, ManaHealByLevel.java, HpByLevel.java, HealPercent.java, HealOverTime.java, CpHealPercent.java, CpHealOverTime.java, ManaHealPercent.java and ManaHealOverTime.java (the restores of HP, CP and MP, instant and over time, with the shots, the magic critical and the class multiplier of a heal) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Stats;

namespace L2.GameServer.Effects;

/// <summary>
/// Restores the target's HP. The amount is the power, plus the square root of the caster's magic attack times the shot multiplier for a magic skill, and the
/// heal effect of the target scales it. The multiplier of a weapon's crystal grade is not applied: the port has no weapon grade before M9a, and the trainers'
/// weapons are C grade, which gives the same multiplier as none. A magic critical triples it, and a character's class multiplies it, for a skill that costs no item.
/// </summary>
public sealed class Heal(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead || effected.IsInvul)
        {
            return;
        }

        var amount = _power;
        var staticShotBonus = 0d;
        var mAtkMul = 1;
        var sps = skill.IsMagic && effector.IsChargedShot(ShotType.SpiritShot);
        var bss = skill.IsMagic && effector.IsChargedShot(ShotType.BlessedSpiritShot);
        if (((sps || bss) && effector is Player { IsMageClass: true }) || effector.IsSummon)
        {
            staticShotBonus = skill.MpConsume;
            mAtkMul = bss ? 4 : 2;
            staticShotBonus *= bss ? 2.4 : 1.0;
        }
        else if ((sps || bss) && effector.IsNpc)
        {
            staticShotBonus = 2.4 * skill.MpConsume;
            mAtkMul = 4;
        }
        else
        {
            mAtkMul = bss ? mAtkMul * 4 : mAtkMul + 1;
        }

        if (!skill.IsStatic)
        {
            amount += staticShotBonus + Math.Sqrt(mAtkMul * effector.MAtk(effector, null));
            amount = effected.CalcStat(Stat.HealEffect, amount, null, null);
            if (effector.IsPlayable && skill.ItemConsumeCount <= 0 && effector.BalanceClassId is { } classId)
            {
                amount *= effector.Combat.ClassBalance.Multiplier(ClassBalanceKey.PlayerHealingSkillMultipliers, classId);
            }

            if (skill.IsMagic && Formulas.CalcMCrit(effector.MCriticalHit(effected, skill)))
            {
                amount *= 3;
            }
        }

        // The heal stops at the value the target can recover to, and never goes below zero.
        amount = Math.Max(Math.Min(amount, effected.MaxRecoverableHp - effected.CurrentHp), 0);
        if (amount != 0)
        {
            effected.CurrentHp += amount;
        }
    }
}

/// <summary>Restores the target's CP by the power, up to the value the target can recover to. A dead target or a door takes none.</summary>
public sealed class CpHeal(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return;
        }

        var amount = Math.Max(Math.Min(_power, effected.MaxRecoverableCp - effected.CurrentCp), 0);
        if (amount != 0)
        {
            effected.CurrentCp += amount;
        }
    }
}

/// <summary>
/// Restores the target's MP by the power, through the MP charge function of the target unless the skill is static, up to the value the target can
/// recover to. A dead or invulnerable target takes none.
/// </summary>
public sealed class ManaHeal(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead || effected.IsInvul)
        {
            return;
        }

        var amount = _power;
        if (!skill.IsStatic)
        {
            amount = effected.CalcStat(Stat.ManaCharge, amount, null, null);
        }

        amount = Math.Max(Math.Min(amount, effected.MaxRecoverableMp - effected.CurrentMp), 0);
        if (amount != 0)
        {
            effected.CurrentMp += amount;
        }
    }
}

/// <summary>
/// Restores the target's MP by the power, through its MP charge function, and less of it when the target is above the level of the skill: 90 per cent at six
/// levels above, down to 10 per cent at fourteen, and nothing from fifteen levels on.
/// </summary>
public sealed class ManaHealByLevel(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead || effected.IsInvul)
        {
            return;
        }

        var amount = effected.CalcStat(Stat.ManaCharge, _power, null, null);
        if (effected.Level > skill.MagicLevel)
        {
            amount *= ReductionAt(effected.Level - skill.MagicLevel);
        }

        amount = Math.Max(Math.Min(amount, effected.MaxRecoverableMp - effected.CurrentMp), 0);
        if (amount != 0)
        {
            effected.CurrentMp += amount;
        }
    }

    /// <summary>The share of the restore that is kept at a difference of levels above the skill's: 1 up to five, and none from fifteen.</summary>
    private static double ReductionAt(int levelDifference) => levelDifference switch
    {
        6 => 0.9,
        7 => 0.8,
        8 => 0.7,
        9 => 0.6,
        10 => 0.5,
        11 => 0.4,
        12 => 0.3,
        13 => 0.2,
        14 => 0.1,
        >= 15 => 0,
        _ => 1,
    };
}

/// <summary>
/// Restores the caster's own HP by the power, up to its maximum, not its recoverable maximum. It acts on the effector, not on the target, as the reference's
/// HpByLevel does.
/// </summary>
public sealed class HpByLevel(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        effector.CurrentHp = Math.Min(effector.CurrentHp + _power, effector.MaxHp);
    }
}

/// <summary>
/// Restores the target's HP by the power's percentage of its maximum, up to the value it can recover to. A dead target takes none. Unlike a heal, it does
/// not check the invulnerability, as the reference's HealPercent does not.
/// </summary>
public sealed class HealPercent(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return;
        }

        var amount = effected.MaxHp * _power / 100.0;
        amount = Math.Max(Math.Min(amount, effected.MaxRecoverableHp - effected.CurrentHp), 0);
        if (amount != 0)
        {
            effected.CurrentHp += amount;
        }
    }
}

/// <summary>
/// Restores the target's HP on each tick by the power, times the ticks of the effect, up to the value it can recover to. A full target is not touched, and
/// the tick says whether the effect goes on, which matters only for a toggle. The reference's regeneration packet is not sent yet: it comes with the client
/// packets of the effects.
/// </summary>
public sealed class HealOverTime(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override bool OnActionTime(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return false;
        }

        var hp = effected.CurrentHp;
        var maxHp = effected.MaxRecoverableHp;

        // The reference does not set the HP when the target is already at its maximum.
        if (hp >= maxHp)
        {
            return false;
        }

        effected.CurrentHp = Math.Min(hp + (_power * TicksMultiplier(effected)), maxHp);
        return skill.IsToggle;
    }
}

/// <summary>Restores the target's CP on each tick by the power, times the ticks of the effect, up to the value it can recover to. A dead or full target is not touched.</summary>
public sealed class CpHealOverTime(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override bool OnActionTime(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return false;
        }

        var cp = effected.CurrentCp;
        var maxCp = effected.MaxRecoverableCp;

        // The reference does not set the CP when the target is already at its maximum.
        if (cp >= maxCp)
        {
            return false;
        }

        effected.CurrentCp = Math.Min(cp + (_power * TicksMultiplier(effected)), maxCp);
        return true;
    }
}

/// <summary>Restores the target's CP by the power's percentage of its maximum, up to the value it can recover to. A dead target takes none.</summary>
public sealed class CpHealPercent(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return;
        }

        var amount = effected.MaxCp * _power / 100.0;
        amount = Math.Max(Math.Min(amount, effected.MaxRecoverableCp - effected.CurrentCp), 0);
        if (amount != 0)
        {
            effected.CurrentCp += amount;
        }
    }
}

/// <summary>Restores the target's MP by the power's percentage of its maximum, up to the value it can recover to. A dead target takes none.</summary>
public sealed class ManaHealPercent(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return;
        }

        var amount = effected.MaxMp * _power / 100.0;
        amount = Math.Max(Math.Min(amount, effected.MaxRecoverableMp - effected.CurrentMp), 0);
        if (amount != 0)
        {
            effected.CurrentMp += amount;
        }
    }
}

/// <summary>
/// Restores the target's MP on each tick by the power, times the ticks of the effect, up to the value it can recover to. A full target keeps the effect
/// going, as the reference's ManaHealOverTime answers, and the result matters only for a toggle.
/// </summary>
public sealed class ManaHealOverTime(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override bool OnActionTime(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return false;
        }

        var mp = effected.CurrentMp;
        var maxMp = effected.MaxRecoverableMp;

        // The reference does not set the MP when the target is already at its maximum, and it answers that the effect goes on.
        if (mp >= maxMp)
        {
            return true;
        }

        effected.CurrentMp = Math.Min(mp + (_power * TicksMultiplier(effected)), maxMp);
        return skill.IsToggle;
    }
}
