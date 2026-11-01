#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/formulas/FuncHenna.java (the six attribute functions the hennas add
// to a character, and their cap of five) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

/// <summary>
/// The henna bonus of one attribute. The reference gives every creature these six functions and lets them apply only to a player, so the port puts them on
/// the character's curves only; a summon has no hennas. The function reads the character's worn hennas when the attribute is calculated, so a change of
/// hennas needs no recalculation.
/// </summary>
public sealed class HennaFunc(Stat stat, BaseStat attribute) : StatFunc(stat, HennaOrder, null, 0, null)
{
    /// <summary>The order the reference's <c>FuncHenna</c> runs at.</summary>
    public const int HennaOrder = 1;

    /// <summary>The attribute the function adds to.</summary>
    public BaseStat Attribute { get; } = attribute;

    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal) =>
        effector is Player player ? initVal + player.HennaBonus(Attribute) : initVal;
}
