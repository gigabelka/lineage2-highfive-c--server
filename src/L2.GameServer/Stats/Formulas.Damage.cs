#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/Formulas.java (calcPhysDam, calcBlowDamage, calcBackstabDamage, calcMagicDam, calcManaDam, calcDamageReflected and calcFallDam, without the cubic variant) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

/// <summary>The reflection of a melee attack: the damage the attacker takes for each hit, and how many hits it is. A critical attack reflects twice.</summary>
/// <param name="Damage">The damage of one reflected hit.</param>
/// <param name="Hits">How many hits the attacker takes: 1, or 2 when the attack was a critical.</param>
public readonly record struct Reflection(double Damage, int Hits);

public static partial class Formulas
{
    /// <summary>
    /// The damage of a physical attack or a physical skill: the attacker's attack against the target's defence, with the proximity, the critical, the
    /// soulshot, the traits, the random damage, the shield and the target's kind. A perfect block gives 1.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="target">The target.</param>
    /// <param name="skill">The skill, or null for an auto attack.</param>
    /// <param name="shld">What the shield did to the attack.</param>
    /// <param name="crit">Whether the attack is critical.</param>
    /// <param name="ss">Whether the weapon was charged with a soulshot.</param>
    public static double CalcPhysDam(Creature attacker, Creature target, IFormulaSkill? skill, ShieldDefence shld, bool crit, bool ss)
    {
        var rules = attacker.Combat.Rules;
        var isPvP = attacker.IsPlayable && target.IsPlayable;
        var isPvE = attacker.IsPlayable && target.IsAttackable;
        var proximityBonus = ProximityBonus(attacker, target);
        var damage = attacker.PAtk(target);
        var defence = target.PDef(attacker);

        if (isPvP)
        {
            defence *= skill is null ? target.CalcStat(Stat.PvpPhysicalDef, 1, null, null) : target.CalcStat(Stat.PvpPhysSkillDef, 1, null, null);
            defence *= Balance(ClassBalanceKey.PvpPhysicalSkillDefenceMultipliers, target);
        }

        switch (shld)
        {
            case ShieldDefence.Succeeded:
                if (!rules.ShieldBlocks)
                {
                    defence += target.ShldDef;
                }

                break;
            case ShieldDefence.PerfectBlock:
                return 1;
        }

        var ssBoost = ss ? 2 : 1;
        damage = skill is not null ? (damage * ssBoost) + skill.GetPower(attacker, target, isPvP, isPvE) : damage * ssBoost;
        if (crit)
        {
            damage = 2 * attacker.CalcStat(Stat.CriticalDamage, 1, target, skill) * attacker.CalcStat(Stat.CriticalDamagePos, 1, target, skill)
                * target.CalcStat(Stat.DefenceCriticalDamage, 1, target, null) * ((76 * damage * proximityBonus) / defence);
            damage += (attacker.CalcStat(Stat.CriticalDamageAdd, 0, target, skill) * 77) / defence;
            damage += target.CalcStat(Stat.DefenceCriticalDamageAdd, 0, target, skill);

            if (skill is null)
            {
                if (isPvP)
                {
                    damage *= Balance(ClassBalanceKey.PvpPhysicalAttackCriticalDamageMultipliers, attacker);
                }
                else if (isPvE)
                {
                    damage *= Balance(ClassBalanceKey.PvePhysicalAttackCriticalDamageMultipliers, attacker);
                }
            }
            else
            {
                if (isPvP)
                {
                    damage *= Balance(ClassBalanceKey.PvpPhysicalSkillCriticalDamageMultipliers, attacker);
                }
                else if (isPvE)
                {
                    damage *= Balance(ClassBalanceKey.PvePhysicalSkillCriticalDamageMultipliers, attacker);
                }
            }
        }
        else
        {
            damage = (76 * damage * proximityBonus) / defence;
        }

        damage *= CalcAttackTraitBonus(attacker, target);

        // The reference draws the random damage here for the kind of attack it is, and draws it again below for every attack.
        if ((skill is null && rules.RandomizeAutoAttackDamage) || (skill is not null && rules.RandomizePhysicalSkillDamage))
        {
            damage *= attacker.RandomDamageMultiplier();
        }

        damage *= attacker.RandomDamageMultiplier();
        if (shld != ShieldDefence.Failed && rules.ShieldBlocks)
        {
            damage -= target.ShldDef;
            if (damage < 0)
            {
                damage = 0;
            }
        }

        if (damage > 0 && damage < 1)
        {
            damage = 1;
        }
        else if (damage < 0)
        {
            damage = 0;
        }

        if (isPvP)
        {
            if (skill is null)
            {
                damage *= attacker.CalcStat(Stat.PvpPhysicalDmg, 1, null, null);
                damage *= Balance(ClassBalanceKey.PvpPhysicalAttackDamageMultipliers, attacker);
            }
            else
            {
                damage *= attacker.CalcStat(Stat.PvpPhysSkillDmg, 1, null, null);
                damage *= Balance(ClassBalanceKey.PvpPhysicalSkillDamageMultipliers, attacker);
            }
        }

        if (skill is not null)
        {
            damage = attacker.CalcStat(Stat.PhysicalSkillPower, damage, null, null);
        }

        damage *= CalcAttributeBonus(attacker, target, skill);
        if (target.IsAttackable)
        {
            if (HasRangedWeapon(attacker))
            {
                damage *= attacker.CalcStat(skill is not null ? Stat.PveBowSkillDmg : Stat.PveBowDmg, 1, null, null);
            }
            else
            {
                damage *= attacker.CalcStat(Stat.PvePhysicalDmg, 1, null, null);
                if (attacker.IsPlayable)
                {
                    damage *= skill is null
                        ? Balance(ClassBalanceKey.PvePhysicalAttackDamageMultipliers, attacker)
                        : Balance(ClassBalanceKey.PvePhysicalSkillDamageMultipliers, attacker);
                }
            }

            if (LevelPenaltyApplies(attacker, target, out var levelDifference))
            {
                if (skill is not null)
                {
                    damage *= RulesStep(rules.NpcSkillDmgPenalty, levelDifference);
                }
                else if (crit)
                {
                    damage *= RulesStep(rules.NpcCritDmgPenalty, levelDifference);
                }
                else
                {
                    damage *= RulesStep(rules.NpcDmgPenalty, levelDifference);
                }
            }
        }

        return damage;
    }

    /// <summary>
    /// The damage of a blow skill: a smaller soulshot boost than a physical attack, a critical composed with the critical rate modifiers, and no
    /// weapon trait under the skill's own. A perfect block gives 1, and the result is never below 1.
    /// </summary>
    public static double CalcBlowDamage(Creature attacker, Creature target, IFormulaSkill skill, ShieldDefence shld, bool ss)
    {
        var defence = target.PDef(attacker);
        switch (shld)
        {
            case ShieldDefence.Succeeded:
                defence += target.ShldDef;
                break;
            case ShieldDefence.PerfectBlock:
                return 1;
        }

        var isPvP = attacker.IsPlayable && target.IsPlayable;
        var isPvE = attacker.IsPlayable && target.IsAttackable;
        var power = skill.GetPower(isPvP, isPvE);
        var proximityBonus = ProximityBonus(attacker, target);
        var ssBoost = ss ? 1.458 : 1;
        var pvpBonus = 1.0;

        if (isPvP)
        {
            pvpBonus = attacker.CalcStat(Stat.PvpPhysSkillDmg, 1, null, null);
            pvpBonus *= Balance(ClassBalanceKey.PvpBlowSkillDamageMultipliers, attacker);
            defence *= target.CalcStat(Stat.PvpPhysSkillDef, 1, null, null);
            defence *= Balance(ClassBalanceKey.PvpBlowSkillDefenceMultipliers, target);
        }

        if (isPvE)
        {
            pvpBonus *= Balance(ClassBalanceKey.PveBlowSkillDamageMultipliers, attacker);
        }

        if (attacker.IsAttackable && target.IsPlayable)
        {
            defence *= Balance(ClassBalanceKey.PveBlowSkillDefenceMultipliers, target);
        }

        var baseMod = (77 * (power + (attacker.PAtk(target) * ssBoost))) / defence;
        var criticalMod = attacker.CalcStat(Stat.CriticalDamage, 1, target, skill);
        var criticalModPos = ((attacker.CalcStat(Stat.CriticalDamagePos, 1, target, skill) - 1) / 2) + 1;
        var criticalVulnMod = target.CalcStat(Stat.DefenceCriticalDamage, 1, target, skill);
        var criticalAddMod = (attacker.CalcStat(Stat.CriticalDamageAdd, 0, null, null) * 6.1 * 77) / defence;
        var criticalAddVuln = target.CalcStat(Stat.DefenceCriticalDamageAdd, 0, target, skill);

        var weaponTraitMod = CalcWeaponTraitBonus(attacker, target);
        var generalTraitMod = CalcGeneralTraitBonus(attacker, target, skill.TraitType, ignoreResistance: false);
        var attributeMod = CalcAttributeBonus(attacker, target, skill);
        var weaponMod = attacker.Combat.Rules.RandomizePhysicalSkillDamage ? attacker.RandomDamageMultiplier() : 1.0;

        var penaltyMod = 1.0;
        if (LevelPenaltyApplies(attacker, target, out var levelDifference))
        {
            penaltyMod *= RulesStep(attacker.Combat.Rules.NpcSkillDmgPenalty, levelDifference);
        }

        var damage = (baseMod * criticalMod * criticalModPos * criticalVulnMod * proximityBonus * pvpBonus) + criticalAddMod + criticalAddVuln;
        damage *= weaponTraitMod;
        damage *= generalTraitMod;
        damage *= attributeMod;
        damage *= weaponMod;
        damage *= penaltyMod;
        return Math.Max(damage, 1);
    }

    /// <summary>
    /// The damage of a backstab skill: the blow's shape, with the power inside the base, the attacker's physical attack, the player's skill damage
    /// classes, and no weapon trait. It is the one skill whose position is the attacker's behind.
    /// </summary>
    public static double CalcBackstabDamage(Creature attacker, Creature target, IFormulaSkill skill, ShieldDefence shld, bool ss)
    {
        var defence = target.PDef(attacker);
        switch (shld)
        {
            case ShieldDefence.Succeeded:
                defence += target.ShldDef;
                break;
            case ShieldDefence.PerfectBlock:
                return 1;
        }

        var isPvP = attacker.IsPlayable && target.IsPlayer;
        var isPvE = attacker.IsPlayable && target.IsAttackable;
        var proximityBonus = ProximityBonus(attacker, target);
        var ssBoost = ss ? 1.458 : 1;
        var pvpBonus = 1.0;

        if (isPvP)
        {
            pvpBonus = attacker.CalcStat(Stat.PvpPhysSkillDmg, 1, null, null);
            pvpBonus *= Balance(ClassBalanceKey.PvpPhysicalSkillDamageMultipliers, attacker);
            defence *= target.CalcStat(Stat.PvpPhysSkillDef, 1, null, null);
            defence *= Balance(ClassBalanceKey.PvpPhysicalSkillDefenceMultipliers, target);
        }

        var baseMod = ((77 * (skill.GetPower(isPvP, isPvE) + attacker.PAtk(target))) / defence) * ssBoost;
        var criticalMod = attacker.CalcStat(Stat.CriticalDamage, 1, target, skill);
        var criticalModPos = ((attacker.CalcStat(Stat.CriticalDamagePos, 1, target, skill) - 1) / 2) + 1;
        var criticalVulnMod = target.CalcStat(Stat.DefenceCriticalDamage, 1, target, skill);
        var criticalAddMod = (attacker.CalcStat(Stat.CriticalDamageAdd, 0, target, skill) * 6.1 * 77) / defence;
        var criticalAddVuln = target.CalcStat(Stat.DefenceCriticalDamageAdd, 0, target, skill);

        var generalTraitMod = CalcGeneralTraitBonus(attacker, target, skill.TraitType, ignoreResistance: false);
        var attributeMod = CalcAttributeBonus(attacker, target, skill);
        var weaponMod = attacker.Combat.Rules.RandomizePhysicalSkillDamage ? attacker.RandomDamageMultiplier() : 1.0;

        var penaltyMod = 1.0;
        if (LevelPenaltyApplies(attacker, target, out var levelDifference))
        {
            penaltyMod *= RulesStep(attacker.Combat.Rules.NpcSkillDmgPenalty, levelDifference);
        }

        var damage = (baseMod * criticalMod * criticalModPos * criticalVulnMod * proximityBonus * pvpBonus) + criticalAddMod + criticalAddVuln;
        damage *= generalTraitMod;
        damage *= attributeMod;
        damage *= weaponMod;
        damage *= penaltyMod;
        return Math.Max(damage, 1);
    }

    /// <summary>
    /// The damage of a magic skill: the magical attack's square root times the power, over the magical defence, with the spiritshot multiplier, the magic
    /// failure (which halves the damage of a player, or sets it to 1) and the critical multiplier.
    /// </summary>
    /// <param name="sps">Whether a spiritshot was charged.</param>
    /// <param name="bss">Whether a blessed spiritshot was charged; it counts four times, the spiritshot two.</param>
    /// <param name="mcrit">Whether the magical attack is critical.</param>
    public static double CalcMagicDam(Creature attacker, Creature target, IFormulaSkill skill, ShieldDefence shld, bool sps, bool bss, bool mcrit)
    {
        var mDef = target.MDef(attacker, skill);
        switch (shld)
        {
            case ShieldDefence.Succeeded:
                mDef += target.ShldDef;
                break;
            case ShieldDefence.PerfectBlock:
                return 1;
        }

        var mAtk = attacker.MAtk(target, skill);
        var isPvP = attacker.IsPlayable && target.IsPlayable;
        var isPvE = attacker.IsPlayable && target.IsAttackable;

        if (isPvP)
        {
            if (skill.IsMagic)
            {
                mDef *= target.CalcStat(Stat.PvpMagicalDef, 1, null, null);
                mDef *= Balance(ClassBalanceKey.PvpMagicalSkillDefenceMultipliers, target);
            }
            else
            {
                mDef *= target.CalcStat(Stat.PvpPhysSkillDef, 1, null, null);
                mDef *= Balance(ClassBalanceKey.PvpPhysicalSkillDefenceMultipliers, target);
            }
        }

        mAtk *= bss ? 4 : sps ? 2 : 1;

        var damage = ((91 * Math.Sqrt(mAtk)) / mDef) * skill.GetPower(attacker, target, isPvP, isPvE);

        if (attacker.Combat.Rules.MagicFailures && !CalcMagicSuccess(attacker, target, skill))
        {
            // The reference checks the success a second time here, and that second draw decides between the half and the 1.
            if (attacker is Player && CalcMagicSuccess(attacker, target, skill) && target.Level - attacker.Level <= 9)
            {
                damage /= 2;
            }
            else if (attacker is Player)
            {
                damage = 1;
            }
        }
        else if (mcrit)
        {
            damage *= attacker.IsPlayer && target.IsPlayer ? 2.5 : 3;
            damage *= attacker.CalcStat(Stat.MagicCritDmg, 1, null, null);
            if (attacker.IsPlayable)
            {
                damage *= target.IsPlayable
                    ? Balance(ClassBalanceKey.PvpMagicalSkillCriticalDamageMultipliers, attacker)
                    : Balance(ClassBalanceKey.PveMagicalSkillCriticalDamageMultipliers, attacker);
            }
        }

        if (attacker.Combat.Rules.RandomizeMagicalSkillDamage)
        {
            damage *= attacker.RandomDamageMultiplier();
        }

        if (isPvP)
        {
            Stat stat;
            if (skill.IsMagic)
            {
                stat = Stat.PvpMagicalDmg;
                damage *= Balance(ClassBalanceKey.PvpMagicalSkillDamageMultipliers, attacker);
            }
            else
            {
                stat = Stat.PvpPhysSkillDmg;
                damage *= Balance(ClassBalanceKey.PvpPhysicalSkillDamageMultipliers, attacker);
            }

            damage *= attacker.CalcStat(stat, 1, null, null);
        }

        damage *= CalcAttributeBonus(attacker, target, skill);

        if (target.IsAttackable)
        {
            damage *= attacker.CalcStat(Stat.PveMagicalDmg, 1, null, null);
            if (attacker is Player)
            {
                damage *= Balance(ClassBalanceKey.PveMagicalSkillDamageMultipliers, attacker);
                if (LevelPenaltyApplies(attacker, target, out var levelDifference))
                {
                    damage *= RulesStep(attacker.Combat.Rules.NpcSkillDmgPenalty, levelDifference);
                }
            }
        }

        return damage;
    }

    /// <summary>
    /// The damage of a mana drain: the magical attack's square root times the power and the target's maximum MP over 97, over the magical defence. A
    /// critical triples it.
    /// </summary>
    public static double CalcManaDam(Creature attacker, Creature target, IFormulaSkill skill, ShieldDefence shld, bool sps, bool bss, bool mcrit)
    {
        var mAtk = attacker.MAtk(target, skill);
        var mDef = target.MDef(attacker, skill);
        var isPvP = attacker.IsPlayable && target.IsPlayable;
        var isPvE = attacker.IsPlayable && target.IsAttackable;
        var mp = (double)target.MaxMp;

        switch (shld)
        {
            case ShieldDefence.Succeeded:
                mDef += target.ShldDef;
                break;
            case ShieldDefence.PerfectBlock:
                return 1;
        }

        mAtk *= bss ? 4 : sps ? 2 : 1;

        var damage = (Math.Sqrt(mAtk) * skill.GetPower(attacker, target, isPvP, isPvE) * (mp / 97)) / mDef;
        damage *= CalcGeneralTraitBonus(attacker, target, skill.TraitType, ignoreResistance: false);

        if (target.IsAttackable)
        {
            damage *= attacker.CalcStat(Stat.PveMagicalDmg, 1, null, null);
            if (attacker is Player)
            {
                damage *= Balance(ClassBalanceKey.PveMagicalSkillDamageMultipliers, attacker);
                if (LevelPenaltyApplies(attacker, target, out var levelDifference))
                {
                    damage *= RulesStep(attacker.Combat.Rules.NpcSkillDmgPenalty, levelDifference);
                }
            }
        }

        if (attacker.Combat.Rules.MagicFailures && !CalcMagicSuccess(attacker, target, skill) && attacker is Player)
        {
            damage /= 2;
        }

        if (mcrit)
        {
            damage *= 3;
        }

        return damage;
    }

    /// <summary>
    /// The damage a target reflects to its attacker, for a melee physical skill with a short range, and only when the target's vengeance roll succeeds.
    /// The reflection is twice as strong on a critical attack, which is the reference's rule; the damage is the caller's to apply.
    /// </summary>
    /// <returns>The reflection, or null when none happens.</returns>
    public static Reflection? CalcDamageReflected(Creature attacker, Creature target, IFormulaSkill skill, bool crit)
    {
        // Only melee skills can be reflected.
        if (skill.IsMagic || skill.CastRange > MeleeAttackRange)
        {
            return null;
        }

        var chance = target.CalcStat(Stat.VengeanceSkillPhysicalDamage, 0, target, skill);
        if (Rnd.Get(100) >= chance)
        {
            return null;
        }

        var counterDamage = ((target.PAtk(attacker) * 10.0) * 70.0) / attacker.PDef(target);
        counterDamage *= CalcWeaponTraitBonus(attacker, target);
        counterDamage *= CalcGeneralTraitBonus(attacker, target, skill.TraitType, ignoreResistance: false);
        counterDamage *= CalcAttributeBonus(attacker, target, skill);
        return new Reflection(counterDamage, crit ? 2 : 1);
    }

    /// <summary>
    /// The damage of a fall, when falling damage is on: the fall height times the maximum HP over 1000, in whole numbers as the reference does it, through
    /// the <c>FALL</c> calculator. A negative height does none.
    /// </summary>
    public static double CalcFallDam(Creature creature, int fallHeight)
    {
        if (!creature.Combat.Rules.EnableFallingDamage || fallHeight < 0)
        {
            return 0;
        }

        return creature.CalcStat(Stat.Fall, (fallHeight * creature.MaxHp) / 1000, null, null);
    }

    /// <summary>The bonus of the position: 1.2 from behind, 1 from the front and 1.1 from the side, as the reference's proximity term has it.</summary>
    private static double ProximityBonus(Creature attacker, Creature target) =>
        attacker.IsBehind(target) ? 1.2 : attacker.IsInFrontOf(target) ? 1 : 1.1;

    /// <summary>The step of a penalty table for a level difference. The last step serves every larger difference.</summary>
    private static double RulesStep(float[] table, int levelDifference) => CombatRules.StepValue(table, levelDifference);
}
