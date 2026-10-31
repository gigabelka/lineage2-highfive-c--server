#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/Formulas.java (calcCrit, calcMCrit, calcAtkBreak, calcPAtkSpd and calcAtkSpd) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;

namespace L2.GameServer.Stats;

public static partial class Formulas
{
    /// <summary>
    /// Whether an attack is critical. A skill's rate is its base times ten and the strength multiplier; an auto attack's is the critical-rate-position
    /// calculator's. Both are on the scale of 1000 and rolled against the target's defence rate.
    /// </summary>
    public static bool CalcCrit(Creature attacker, Creature target, IFormulaSkill? skill = null)
    {
        double rate = skill is not null
            ? skill.BaseCritRate * 10 * attacker.BaseBonus(BaseStat.Strength)
            : attacker.CalcStat(Stat.CriticalRatePos, attacker.CriticalHit(target, null), target, skill);

        var isPvP = attacker.IsPlayable && target.IsPlayable;
        if (skill is null)
        {
            if (isPvP)
            {
                rate *= Balance(ClassBalanceKey.PvpPhysicalAttackCriticalChanceMultipliers, attacker);
            }
            else if (attacker.IsPlayable && target.IsAttackable)
            {
                rate *= Balance(ClassBalanceKey.PvePhysicalAttackCriticalChanceMultipliers, attacker);
            }
        }
        else
        {
            if (isPvP)
            {
                rate *= Balance(ClassBalanceKey.PvpPhysicalSkillCriticalChanceMultipliers, attacker);
            }
            else if (attacker.IsPlayable && target.IsAttackable)
            {
                rate *= Balance(ClassBalanceKey.PvePhysicalSkillCriticalChanceMultipliers, attacker);
            }
        }

        return (target.CalcStat(Stat.DefenceCriticalRate, rate, null, null) + target.CalcStat(Stat.DefenceCriticalRateAdd, 0, null, null)) > Rnd.Get(1000);
    }

    /// <summary>Whether a magical attack is critical: the rate, on the scale of 1000, against a roll of the same scale.</summary>
    public static bool CalcMCrit(double mRate) => mRate > Rnd.Get(1000);

    /// <summary>
    /// Whether a hit interrupts the target's cast or its bow attack. A target that is channelling, a raid, or invulnerable is never interrupted, and
    /// a target that is doing neither has no chance. The chance grows with the damage and falls with the target's mentality.
    /// </summary>
    /// <returns>True when the attack is cancelled.</returns>
    public static bool CalcAtkBreak(Creature target, double dmg)
    {
        if (target.IsChanneling)
        {
            return false;
        }

        double init = 0;
        if (target.Combat.Rules.CancelCast && target.IsCastingNow)
        {
            init = 15;
        }

        if (target.Combat.Rules.CancelBow && target.IsAttackingNow && target.HasActiveWeapon && target.AttackType == WeaponType.Bow)
        {
            init = 15;
        }

        if (target.IsRaid || target.IsInvul || init <= 0)
        {
            return false;
        }

        init += Math.Sqrt(13 * dmg);
        init -= (target.BaseBonus(BaseStat.Mentality) * 100) - 100;
        var rate = Math.Clamp(target.CalcStat(Stat.AttackCancel, init, null, null), 1, 99);
        return Rnd.Get(100) < rate;
    }

    /// <summary>The delay of an auto attack, in milliseconds: 2700 for a rate under 2, and 470000 over the rate otherwise.</summary>
    public static int CalcPAtkSpd(Creature attacker, Creature target, double rate)
    {
        if (rate < 2)
        {
            return 2700;
        }

        return (int)(470000 / rate);
    }

    /// <summary>
    /// The casting time of a skill, in milliseconds: the skill's time over the magical attack speed, times 333, for a magic skill, and over the physical
    /// attack speed, times 300, for any other.
    /// </summary>
    public static int CalcAtkSpd(Creature attacker, IFormulaSkill skill, double skillTime)
    {
        if (skill.IsMagic)
        {
            return (int)((skillTime / attacker.MAtkSpd) * 333);
        }

        return (int)((skillTime / attacker.PAtkSpd) * 300);
    }
}
