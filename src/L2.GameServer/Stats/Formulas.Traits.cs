#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/Formulas.java (calcAttributeBonus, calcGeneralTraitBonus, calcWeaponTraitBonus and calcAttackTraitBonus) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Items;

namespace L2.GameServer.Stats;

public static partial class Formulas
{
    /// <summary>
    /// The element bonus of an attack: the attack's element power against the target's resistance to it. A higher power gives up to 25 per cent more,
    /// and a lower one up to 25 per cent less, on a root that saturates. Without a skill element, the attacker's dominant element is used.
    /// </summary>
    public static double CalcAttributeBonus(Creature attacker, Creature target, IFormulaSkill? skill)
    {
        int attackAttribute;
        int defenceAttribute;
        if (skill is not null && skill.Element != Elements.None)
        {
            attackAttribute = attacker.AttackElementValue(skill.Element) + skill.ElementPower;
            defenceAttribute = target.DefenseElementValue(skill.Element);
        }
        else
        {
            attackAttribute = attacker.AttackElementValue(attacker.AttackElement);
            defenceAttribute = target.DefenseElementValue(attacker.AttackElement);
        }

        var diff = attackAttribute - defenceAttribute;
        if (diff > 0)
        {
            return Math.Min(1.025 + (Math.Sqrt(Math.Pow(diff, 3) / 2) * 0.0001), 1.25);
        }

        if (diff < 0)
        {
            return Math.Max(0.975 - (Math.Sqrt(Math.Pow(-diff, 3) / 2) * 0.0001), 0.75);
        }

        return 1;
    }

    /// <summary>
    /// The trait bonus of a skill against a target. A trait of no class gives 1, and a trait the target is immune to gives 0. A weakness applies only when
    /// both sides have it; a resistance is skipped when it is ignored. The difference of the two values, plus one, is held between 0.05 and 2.
    /// </summary>
    public static double CalcGeneralTraitBonus(Creature attacker, Creature target, TraitType traitType, bool ignoreResistance)
    {
        if (traitType == TraitType.None)
        {
            return 1.0;
        }

        if (target.Stats.IsTraitInvul(traitType))
        {
            return 0;
        }

        switch (traitType.Kind())
        {
            case 2:
                if (!attacker.Stats.HasAttackTrait(traitType) || !target.Stats.HasDefenceTrait(traitType))
                {
                    return 1.0;
                }

                break;
            case 3:
                if (ignoreResistance)
                {
                    return 1.0;
                }

                break;
            default:
                return 1.0;
        }

        var result = (attacker.Stats.AttackTrait(traitType) - target.Stats.DefenceTrait(traitType)) + 1.0;
        return Math.Clamp(result, 0.05, 2.0);
    }

    /// <summary>The bonus of the attacker's weapon class against the target's defence trait of that class: 1 minus the target's excess resistance.</summary>
    public static double CalcWeaponTraitBonus(Creature attacker, Creature target)
    {
        var trait = attacker.AttackType.TraitOf();
        var result = target.Stats.DefenceTrait(trait) - 1.0;
        return 1.0 - result;
    }

    /// <summary>
    /// The bonus of the attack as a whole: the weapon class bonus times every weakness bonus, held between 0.05 and 2. A zero in either gives zero.
    /// </summary>
    public static double CalcAttackTraitBonus(Creature attacker, Creature target)
    {
        var weaponTraitBonus = CalcWeaponTraitBonus(attacker, target);
        if (weaponTraitBonus == 0)
        {
            return 0;
        }

        var weaknessBonus = 1.0;
        foreach (var trait in Enum.GetValues<TraitType>())
        {
            if (trait.Kind() == 2)
            {
                weaknessBonus *= CalcGeneralTraitBonus(attacker, target, trait, ignoreResistance: true);
                if (weaknessBonus == 0)
                {
                    return 0;
                }
            }
        }

        return Math.Clamp(weaponTraitBonus * weaknessBonus, 0.05, 2.0);
    }
}
