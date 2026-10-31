#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/Formulas.java (calcHitMiss, calcShldUse, calcPhysicalSkillEvasion, calcBlowSuccess and calcLvlBonusMod) and util/LocationUtil.java (convertHeadingToDegree) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;

namespace L2.GameServer.Stats;

public static partial class Formulas
{
    /// <summary>
    /// Whether an auto attack misses. The chance is accuracy minus evasion, twice, plus 80, times ten and times the place bonus, held between 200 and 980
    /// of 1000; the attack misses when the roll is above it.
    /// </summary>
    public static bool CalcHitMiss(Creature attacker, Creature target)
    {
        var bonus = attacker.Combat.HitConditions.ConditionBonus(
            attacker.Z - target.Z,
            attacker.Registry.Clock.IsNight,
            attacker.IsBehind(target),
            attacker.IsInFrontOf(target));
        return HitChance(attacker.Accuracy, target.EvasionRate(attacker), bonus) < Rnd.Get(1000);
    }

    /// <summary>
    /// The chance of a hit, on the scale of 1000: the accuracy minus the evasion, twice, plus 80, times ten and times the place bonus, held between 200 and
    /// 980. The attack misses when the roll is above it.
    /// </summary>
    public static int HitChance(int accuracy, int evasion, double conditionBonus)
    {
        var chance = (80 + (2 * (accuracy - evasion))) * 10;
        chance = (int)(chance * conditionBonus);
        chance = Math.Max(chance, 200);
        return Math.Min(chance, 980);
    }

    /// <summary>
    /// What the target's shield does to an attack. A skill that ignores shields, a target with no shield, and a target that the attack reaches from
    /// outside its shield's angle are never blocked. A bow attack's rate is 30 per cent higher. A perfect block is the first roll, and a block the second.
    /// </summary>
    public static ShieldDefence CalcShldUse(Creature attacker, Creature target, IFormulaSkill? skill)
    {
        if (skill is not null && skill.IgnoreShield)
        {
            return ShieldDefence.Failed;
        }

        if (target.SecondaryArmor != ShieldKind.Shield)
        {
            return ShieldDefence.Failed;
        }

        var shldRate = target.CalcStat(Stat.ShieldRate, 0, attacker, null) * target.BaseBonus(BaseStat.Dexterity);
        if (shldRate <= 1e-6)
        {
            return ShieldDefence.Failed;
        }

        var degreeSide = (int)target.CalcStat(Stat.ShieldDefenceAngle, 0, null, null) + 120;
        if (degreeSide < 360 && Math.Abs(target.CalculateDirectionTo(attacker) - (target.Heading / 182.044444444)) > (degreeSide / 2))
        {
            return ShieldDefence.Failed;
        }

        var success = ShieldDefence.Failed;
        if (attacker.HasActiveWeapon && attacker.AttackType == WeaponType.Bow)
        {
            shldRate *= 1.3;
        }

        if (shldRate > 0 && (100 - target.Combat.Rules.PerfectShieldBlockRate) < Rnd.Get(100))
        {
            success = ShieldDefence.PerfectBlock;
        }
        else if (shldRate > Rnd.Get(100))
        {
            success = ShieldDefence.Succeeded;
        }

        return success;
    }

    /// <summary>Whether a physical skill is dodged. A magic skill and a debuff are never dodged; the roll is against the target's physical-skill-evasion stat.</summary>
    public static bool CalcPhysicalSkillEvasion(Creature creature, Creature target, IFormulaSkill skill)
    {
        if (skill.IsMagic || skill.IsDebuff)
        {
            return false;
        }

        return Rnd.Get(100) < target.CalcStat(Stat.PSkillEvasion, 0, null, skill);
    }

    /// <summary>
    /// Whether a blow lands: the blow chance, times the dexterity multiplier and the side the blow comes from (2 from behind, 1.5 from the side and 1 from
    /// the front), through the blow-rate calculator.
    /// </summary>
    public static bool CalcBlowSuccess(Creature creature, Creature target, IFormulaSkill skill)
    {
        var dexMod = creature.BaseBonus(BaseStat.Dexterity);
        var sideMod = creature.IsInFrontOf(target) ? 1 : creature.IsBehind(target) ? 2 : 1.5;
        var baseRate = skill.BlowChance * dexMod * sideMod;
        var rate = creature.CalcStat(Stat.BlowRate, baseRate, target, null);
        return Rnd.Get(100) < rate;
    }

    /// <summary>
    /// The bonus that an effect's level gives: the skill's level-bonus rate, and the difference between the attacker's level and the target's, both
    /// as fractions of a hundred. The skill's magic level is used when it has one.
    /// </summary>
    public static double CalcLvlBonusMod(Creature attacker, Creature target, IFormulaSkill skill)
    {
        var attackerLvl = skill.MagicLevel > 0 ? skill.MagicLevel : attacker.Level;
        var skillLevelBonusRateMod = 1 + (skill.LvlBonusRate / 100.0);
        var lvlMod = 1 + ((attackerLvl - target.Level) / 100.0);
        return skillLevelBonusRateMod * lvlMod;
    }
}
