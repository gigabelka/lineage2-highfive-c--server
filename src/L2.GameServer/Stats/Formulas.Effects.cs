#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/Formulas.java (calcMagicAffected, calcEffectSuccess, calcMagicSuccess, calcProbability, calcSkillMastery, calcEffectAbnormalTime, calcBuffDebuffReflection, calcCancelStealEffects, calcCancelSuccess and calculateSkillResurrectRestorePercent) and util/MathUtil.java (pow, by repeated squaring, which the reference uses) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Effects;
using L2.GameServer.Items;

namespace L2.GameServer.Stats;

public static partial class Formulas
{
    /// <summary>
    /// Whether a magical effect affects its target. The attack is twice the magical attack, against the target's magical defence for an active harmful
    /// skill, and a Gaussian term is added. The reference marks this formula as unchecked; the port keeps it as it is.
    /// </summary>
    public static bool CalcMagicAffected(Creature actor, Creature target, IFormulaSkill skill)
    {
        double defence = 0;
        if (skill.IsActive && skill.HasNegativeEffect)
        {
            defence = target.MDef(actor, skill);
        }

        var attack = 2 * actor.MAtk(target, skill) * CalcGeneralTraitBonus(actor, target, skill.TraitType, ignoreResistance: false);
        var d = (attack - defence) / (attack + defence);

        if (skill.IsDebuff && target.CalcStat(Stat.DebuffImmunity, 0, null, skill) > 0)
        {
            return false;
        }

        d += 0.5 * Rnd.NextGaussian();
        return d > 0;
    }

    /// <summary>
    /// Whether an effect lands on its target. A debuff immunity stops a debuff outright. A skill with no chance, or one above 99, always lands. Otherwise
    /// the chance is the level and activation rate, against the target's characteristic, with the element, the trait, the buff or debuff vulnerability
    /// and, for a magic skill, the magical attack against the target's magical defence. A blessed spiritshot counts three times in that attack. The
    /// result is held between the skill's minimum and maximum chance.
    /// </summary>
    public static bool CalcEffectSuccess(Creature attacker, Creature target, IFormulaSkill skill)
    {
        if (skill.IsDebuff && target.CalcStat(Stat.DebuffImmunity, 0, attacker, skill) > 0)
        {
            return false;
        }

        var activateRate = skill.ActivateRate;
        if (activateRate == -1 || activateRate > 99 || skill.BasicProperty is null)
        {
            return true;
        }

        var magicLevel = skill.MagicLevel;
        if (magicLevel <= -1)
        {
            magicLevel = target.Level + 3;
        }

        var targetBaseStat = skill.BasicProperty switch
        {
            BaseStat.Strength => target.Strength,
            BaseStat.Dexterity => target.Dexterity,
            BaseStat.Constitution => target.Constitution,
            BaseStat.Intelligence => target.Intelligence,
            BaseStat.Mentality => target.Mentality,
            BaseStat.Wittiness => target.Wittiness,
            _ => 0,
        };

        var baseMod = ((((magicLevel - target.Level) + 3) * skill.LvlBonusRate) + activateRate + 30.0) - targetBaseStat;
        var elementMod = CalcAttributeBonus(attacker, target, skill);
        var traitMod = CalcGeneralTraitBonus(attacker, target, skill.TraitType, ignoreResistance: false);
        var buffDebuffMod = 1 + (target.CalcStat(skill.IsDebuff ? Stat.DebuffVuln : Stat.BuffVuln, 1, null, null) / 100);

        var mAtkMod = 1.0;
        if (skill.IsMagic)
        {
            var mAtk = attacker.MAtk(null, null);
            var value = 0.0;
            if (attacker.IsChargedShot(ShotType.BlessedSpiritShot))
            {
                value = mAtk * 3.0;
            }

            value += mAtk;
            mAtkMod = (Math.Sqrt(value) / target.MDef(null, null)) * 11.0;
        }

        var rate = baseMod * elementMod * traitMod * mAtkMod * buffDebuffMod;
        var finalRate = traitMod > 0 ? Math.Clamp(rate, skill.MinChance, skill.MaxChance) : 0;
        return finalRate > Rnd.Get(100);
    }

    /// <summary>
    /// Whether a magical skill hits. A skill with no power to measure, or with an activation above 99, always hits. The chance falls by 1.3 to the power of
    /// the level gap, with the magical resistance of the target and, against a monster three or more levels above the attacker, the monster's penalty.
    /// </summary>
    public static bool CalcMagicSuccess(Creature attacker, Creature target, IFormulaSkill skill)
    {
        var rules = attacker.Combat.Rules;
        if (skill.Power == -1 || skill.ActivateRate > 99)
        {
            return true;
        }

        var levelGap = target.Level - (rules.CalculateMagicSuccessBySkillMagicLevel && skill.MagicLevel > 0 ? skill.MagicLevel : attacker.Level);
        var lvlModifier = Power(1.3, levelGap);
        float targetModifier = 1;
        if (target.IsAttackable && !target.IsRaid && target.Level >= rules.MinNpcLevelForMagicPenalty)
        {
            if (attacker is Player player && target.Level - player.Level >= 3)
            {
                var levelDifference = target.Level - player.Level - 2;
                targetModifier = CombatRules.StepValue(rules.NpcSkillChancePenalty, levelDifference);
            }
        }

        var resModifier = target.CalcStat(Stat.MagicSuccessRes, 1, null, skill);
        var rate = 100 - (int)Geometry.JavaRound((float)(lvlModifier * targetModifier * resModifier));
        return Rnd.Get(100) < rate;
    }

    /// <summary>
    /// The chance of a probability effect (a cancel, a hate change, a turn): the magic level and the base chance, against the target's level and its
    /// intelligence, with the element and the trait.
    /// </summary>
    public static bool CalcProbability(double baseChance, Creature attacker, Creature target, IFormulaSkill skill)
    {
        var chance = ((((skill.MagicLevel + baseChance) - target.Level) + 30) - target.Intelligence)
            * CalcAttributeBonus(attacker, target, skill)
            * CalcGeneralTraitBonus(attacker, target, skill.TraitType, ignoreResistance: false);
        return Rnd.Get(100) < chance;
    }

    /// <summary>
    /// Whether skill mastery procs for a skill. Only a player with a non-static skill can, and the mastery value picks the characteristic that drives the
    /// chance: value 1 uses the strength and value 4 the intelligence. Any other value never procs.
    /// </summary>
    public static bool CalcSkillMastery(Creature actor, IFormulaSkill skill)
    {
        if (actor is not Player player || skill.IsStatic)
        {
            return false;
        }

        var value = (int)actor.CalcStat(Stat.SkillMastery, 0, null, null);
        if (value == 0)
        {
            return false;
        }

        double chance = 0;
        switch (value)
        {
            case 1:
                chance = actor.BaseBonus(BaseStat.Strength);
                break;
            case 4:
                chance = actor.BaseBonus(BaseStat.Intelligence);
                break;
        }

        chance *= actor.CalcStat(Stat.SkillMasteryRate, 1, null, null);
        return Rnd.Get(100) < (chance * Balance(ClassBalanceKey.SkillMasteryChanceMultipliers, player));
    }

    /// <summary>
    /// The duration of an effect, in the datapack's units. A passive or a toggle lasts for ever (-1). A servitor halves an instant effect, and skill
    /// mastery doubles the duration. A debuff's duration is shortened by the resistances, and never below half of the skill's time, when the setting
    /// is on.
    /// </summary>
    /// <param name="caster">The creature that cast the skill, or null when the caster is unknown. The reference reads the caster's mastery, so a null caster has none.</param>
    public static int CalcEffectAbnormalTime(Creature? caster, Creature? target, IFormulaSkill skill)
    {
        var time = skill.IsPassive || skill.IsToggle ? -1 : skill.AbnormalTime;
        if (target is not null && target.IsServitor && skill.IsAbnormalInstant)
        {
            time /= 2;
        }

        if (caster is not null && CalcSkillMastery(caster, skill))
        {
            time *= 2;
        }

        if (caster is not null && target is not null && skill.IsDebuff && caster.Combat.Rules.DebuffDurationUsesResists && time > 0)
        {
            var statMod = skill.BasicProperty is { } basic ? target.BaseBonus(basic) : 1;
            var resMod = CalcGeneralTraitBonus(caster, target, skill.TraitType, ignoreResistance: false);
            var lvlBonusMod = CalcLvlBonusMod(caster, target, skill);
            var elementMod = CalcAttributeBonus(caster, target, skill);
            time = (int)Math.Ceiling(Math.Clamp((time * resMod * lvlBonusMod * elementMod) / statMod, time * 0.5, time));
        }

        return time;
    }

    /// <summary>
    /// Whether a buff or a debuff is reflected by the target: a flat roll against its reflect stat for the kind of skill. Only a debuff with a real
    /// activation rate is reflected.
    /// </summary>
    public static bool CalcBuffDebuffReflection(Creature target, IFormulaSkill skill)
    {
        if (!skill.IsDebuff || skill.ActivateRate == -1)
        {
            return false;
        }

        var reflectChance = target.CalcStat(skill.IsMagic ? Stat.ReflectSkillMagic : Stat.ReflectSkillPhysic, 0, null, skill);
        return reflectChance > Rnd.Get(100);
    }

    /// <summary>
    /// The buffs or the debuffs that a cancel or a steal takes off the target. The "buff" slot reads the buffs, the triggered buffs and the dances, from the
    /// last one to the first, and each is taken off when its skill can be stolen and the roll of <see cref="CalcCancelSuccess"/> passes. The rate is cut by
    /// the target's resistance to cancelling and the creature's cancelling proficiency. The "debuff" slot takes each debuff that can be dispelled with the
    /// plain rate. Any other slot takes nothing. The list stops at the maximum the datapack gives.
    /// </summary>
    public static List<BuffInfo> CalcCancelStealEffects(Creature creature, Creature target, IFormulaSkill skill, string? slot, int rate, int max)
    {
        var canceled = new List<BuffInfo>(max);
        switch (slot)
        {
            case "buff":
            {
                var cancelMagicLvl = skill.MagicLevel;
                var vuln = target.CalcStat(Stat.CancelVuln, 0, target, null);
                var prof = creature.CalcStat(Stat.CancelProf, 0, target, null);
                var resMod = 1 + (((vuln + prof) * -1) / 100);
                var finalRate = rate / resMod;

                var buffs = target.Effects.Buffs.Concat(target.Effects.TriggeredBuffs).Concat(target.Effects.Dances).ToList();
                for (var i = buffs.Count - 1; i >= 0; i--)
                {
                    var info = buffs[i];
                    if (!info.Skill.CanBeStolen || !CalcCancelSuccess(info, cancelMagicLvl, (int)finalRate, skill))
                    {
                        continue;
                    }

                    canceled.Add(info);
                    if (canceled.Count >= max)
                    {
                        break;
                    }
                }

                break;
            }
            case "debuff":
            {
                var debuffs = target.Effects.Debuffs;
                for (var i = debuffs.Count - 1; i >= 0; i--)
                {
                    var info = debuffs[i];
                    if (info.Skill.IsDebuff && info.Skill.CanBeDispelled && Rnd.Get(100) <= rate)
                    {
                        canceled.Add(info);
                        if (canceled.Count >= max)
                        {
                            break;
                        }
                    }
                }

                break;
            }
        }

        return canceled;
    }

    /// <summary>
    /// Whether one buff is taken off by a cancel of the given rate. The rate grows by one per cent for each level the cancelling skill is above the buff's
    /// magic level, and the result is held between the cancelling skill's minimum and maximum chance.
    /// </summary>
    public static bool CalcCancelSuccess(BuffInfo info, int cancelMagicLvl, int rate, IFormulaSkill skill)
    {
        var buffMagicLvl = info.Skill.MagicLevel;
        var chance = (int)(rate * (buffMagicLvl > 0 ? 1 + ((cancelMagicLvl - buffMagicLvl) / 100.0) : 1));
        return Rnd.Get(100) < Math.Clamp(chance, (int)skill.MinChance, (int)skill.MaxChance);
    }

    /// <summary>
    /// The share of the experience a resurrection skill restores: the base share times the wit multiplier of the caster, but never more than 20 points
    /// above the base, and held between the base and 90. A base of 0 or 100 is kept as it is.
    /// </summary>
    public static double CalculateSkillResurrectRestorePercent(double baseRestorePercent, Creature? caster)
    {
        if (baseRestorePercent is 0 or 100)
        {
            return baseRestorePercent;
        }

        var restorePercent = baseRestorePercent * (caster is null ? 1 : caster.BaseBonus(BaseStat.Wittiness));
        if (restorePercent - baseRestorePercent > 20.0)
        {
            restorePercent += 20.0;
        }

        restorePercent = Math.Max(restorePercent, baseRestorePercent);
        return Math.Min(restorePercent, 90.0);
    }

    /// <summary>
    /// The reference's <c>MathUtil.pow</c>: the power by repeated squaring, which can differ from <see cref="Math.Pow"/> in the last digits, and a negative
    /// exponent is the reciprocal of the positive one.
    /// </summary>
    private static double Power(double value, int exponent)
    {
        if (exponent == 0)
        {
            return 1.0;
        }

        if (exponent < 0)
        {
            return 1.0 / Power(value, -exponent);
        }

        var result = 1.0;
        while (exponent != 0)
        {
            if ((exponent & 1) != 0)
            {
                result *= value;
            }

            value *= value;
            exponent >>= 1;
        }

        return result;
    }
}
