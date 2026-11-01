#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/FuncEnchant.java and FuncEnchantHp.java (the attack, the defence and the HP an enchanted item adds; the Olympiad clamp is not ported) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Items;

namespace L2.GameServer.Stats;

/// <summary>
/// The function an enchanted weapon or armour adds to its attack, magic attack, power defence or magic defence, as the reference's <c>FuncEnchant</c>
/// computes it: three levels at the item's own rate, and each level above three at twice that rate. The Olympiad's enchant limit is not ported, because the
/// port has no Olympiad.
/// </summary>
public sealed class EnchantFunc(Stat stat, int order, ItemInstance item, double value, IStatCondition? applyCondition)
    : StatFunc(stat, order, item, value, applyCondition)
{
    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal)
    {
        if (!Applies(effector, effected, skill) || Owner is not ItemInstance item)
        {
            return initVal;
        }

        var enchant = item.EnchantLevel;
        if (enchant <= 0)
        {
            return initVal;
        }

        var overenchant = 0;
        if (enchant > 3)
        {
            overenchant = enchant - 3;
            enchant = 3;
        }

        if (Stat is Stat.PowerDefence or Stat.MagicDefence)
        {
            return initVal + enchant + (3 * overenchant);
        }

        if (Stat == Stat.MagicAttack)
        {
            var perLevel = item.Template.Grade switch
            {
                ItemGrade.S => 4,
                ItemGrade.A or ItemGrade.B or ItemGrade.C => 3,
                _ => 2,
            };
            return initVal + (perLevel * enchant) + ((perLevel * 2) * overenchant);
        }

        if (item.Template.Kind != ItemKind.Weapon)
        {
            return initVal;
        }

        var twoHanded = item.Template.BodyPart == BodyPart.LRHand;
        var weaponType = item.Template.WeaponType;
        var (perEnchant, perOverEnchant) = item.Template.Grade switch
        {
            ItemGrade.S => twoHanded
                ? weaponType switch { WeaponType.Bow => (10, 20), WeaponType.Crossbow => (7, 14), _ => (6, 12) }
                : (5, 10),
            ItemGrade.A => twoHanded
                ? weaponType switch { WeaponType.Bow => (8, 16), WeaponType.Crossbow => (6, 12), _ => (5, 10) }
                : (4, 8),
            ItemGrade.B or ItemGrade.C => twoHanded
                ? weaponType switch { WeaponType.Bow => (6, 12), WeaponType.Crossbow => (5, 10), _ => (4, 8) }
                : (3, 6),
            _ => weaponType switch { WeaponType.Bow => (4, 8), WeaponType.Crossbow => (3, 6), _ => (2, 4) },
        };
        return initVal + (perEnchant * enchant) + (perOverEnchant * overenchant);
    }
}

/// <summary>The HP an enchanted piece of armour adds, from the grade table of <c>stats/enchantHPBonus.xml</c>, as the reference's <c>FuncEnchantHp</c> gives it.</summary>
public sealed class EnchantHpFunc(Stat stat, int order, ItemInstance item, EnchantHpBonuses? bonuses, IStatCondition? applyCondition)
    : StatFunc(stat, order, item, 0, applyCondition)
{
    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal)
    {
        if (!Applies(effector, effected, skill) || Owner is not ItemInstance item)
        {
            return initVal;
        }

        return initVal + (bonuses?.BonusOf(item) ?? 0);
    }
}

/// <summary>
/// Builds the enchant functions of an item's templates. The item is the owner of the function, so taking the item off removes them with the other functions
/// of the item (<c>CreatureStats.RemoveOwner</c>), and the function reads the item's current enchant level, so an enchant needs no re-adding.
/// </summary>
public static class EnchantFuncs
{
    /// <summary>The reference's default orders: the enchant function with the sets (0), and the enchant HP after the additions (40).</summary>
    private const int EnchantOrder = 0;
    private const int EnchantHpOrder = 40;

    /// <summary>Builds the function of an <c>enchant</c> or <c>enchanthp</c> template of an item.</summary>
    /// <exception cref="InvalidDataException">The template is neither, or its statistic is not one the datapack names.</exception>
    public static StatFunc Create(FuncTemplate template, ItemInstance item, EnchantHpBonuses? bonuses) => template.Name.ToLowerInvariant() switch
    {
        "enchant" => new EnchantFunc(StatNames.FromXmlName(template.Stat), template.Order >= 0 ? template.Order : EnchantOrder, item, template.Value, null),
        "enchanthp" => new EnchantHpFunc(StatNames.FromXmlName(template.Stat), template.Order >= 0 ? template.Order : EnchantHpOrder, item, bonuses, null),
        _ => throw new InvalidDataException($"{template.Name} is not an enchant function."),
    };
}
