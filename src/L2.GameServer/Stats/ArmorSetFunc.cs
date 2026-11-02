#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/formulas/FuncArmorSet.java (the attribute bonuses a complete armour
// set gives, read from the set of the worn chest) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

/// <summary>
/// The attribute bonus of a complete armour set. As the reference's <c>FuncArmorSet</c>, the function reads the set of the chest the character wears and
/// adds its bonus for the attribute, and only for a player: a summon never inherits the set. The set is read when the attribute is calculated, so the
/// bonus follows the paperdoll without a recalculation.
/// </summary>
public sealed class ArmorSetFunc(Stat stat, BaseStat attribute) : StatFunc(stat, ArmorSetOrder, null, 0, null)
{
    /// <summary>The order the reference's <c>FuncArmorSet</c> runs at.</summary>
    public const int ArmorSetOrder = 1;

    /// <summary>The attribute the function adds to.</summary>
    public BaseStat Attribute { get; } = attribute;

    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal)
    {
        if (effector is not Player player || player.Inventory.ItemInSlot(Paperdoll.Chest) is not { } chest)
        {
            return initVal;
        }

        var set = player.Inventory.ArmorSets.FirstOrDefault(candidate =>
            candidate.ContainsChest(chest.Template.Id) && candidate.IsComplete(player.Inventory.WornTemplates));
        return set is null ? initVal : initVal + set.Bonus(Attribute);
    }
}
