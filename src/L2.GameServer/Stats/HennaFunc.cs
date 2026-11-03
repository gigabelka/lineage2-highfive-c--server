#nullable enable
// Reimplemented from the behaviour of L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/formulas/FuncHenna.java (the attribute
// bonus of the hennas a character wears, capped at five), without its code: the bonus is the port's own Actors/PlayerHennas.HennaBonus, which follows the
// MIT Player.java. That reference file is GPL; this one is the port's own under the MIT licence (see PLAN.md, Licensing).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

/// <summary>
/// The henna bonus of one attribute. The bonus comes from the character's worn hennas when the attribute is calculated, so a change of hennas needs no
/// recalculation. Only a player draws hennas, so a summon has none.
/// </summary>
public sealed class HennaFunc(Stat stat, BaseStat attribute) : StatFunc(stat, HennaOrder, null, 0, null)
{
    /// <summary>The order the bonus is added at.</summary>
    public const int HennaOrder = 1;

    /// <summary>The attribute the function adds to.</summary>
    public BaseStat Attribute { get; } = attribute;

    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal) =>
        effector is Player player ? initVal + player.HennaBonus(Attribute) : initVal;
}
