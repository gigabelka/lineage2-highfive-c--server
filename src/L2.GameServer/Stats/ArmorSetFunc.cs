#nullable enable
// Reimplemented from the behaviour of L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/formulas/FuncArmorSet.java (the attribute
// bonus of a complete armour set), without its code: the lookup lives in the port's own Items/PlayerInventory.ArmorSetBonus, which reads the worn chest and
// its set. That reference file is GPL; this one is the port's own under the MIT licence (see PLAN.md, Licensing).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

/// <summary>
/// The attribute bonus of a complete armour set: the function reads the character's inventory, which knows the set of the worn chest, and adds the bonus of
/// the attribute. Only a player has a paperdoll, so a summon never inherits the set. The set is read when the attribute is calculated, so the bonus follows
/// the paperdoll without a recalculation.
/// </summary>
public sealed class ArmorSetFunc(Stat stat, BaseStat attribute) : StatFunc(stat, ArmorSetOrder, null, 0, null)
{
    /// <summary>The order the bonus is added at.</summary>
    public const int ArmorSetOrder = 1;

    /// <summary>The attribute the function adds to.</summary>
    public BaseStat Attribute { get; } = attribute;

    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal) =>
        effector is Player player ? initVal + player.Inventory.ArmorSetBonus(Attribute) : initVal;
}
