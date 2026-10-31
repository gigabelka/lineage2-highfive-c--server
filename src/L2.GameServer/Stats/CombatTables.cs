#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/BaseStat.java, data/xml/HitConditionBonusData.java and config/custom/ClassBalanceConfig.java (the tables the combat formulas read, gathered for the world) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

/// <summary>
/// The tables the combat formulas read from the world: the multiplier of each characteristic value, the bonus of an attack's position, the class
/// multipliers, and the settings. The world holds them, so a creature reaches them through its registry as the reference reaches its statics.
/// </summary>
public sealed record CombatTables(BaseStatBonus StatBonus, HitConditionBonus HitConditions, ClassBalance ClassBalance, CombatRules Rules)
{
    /// <summary>Gathers the datapack tables with the settings and the class multipliers that the configuration gives.</summary>
    public static CombatTables From(GameData data, CombatRules rules, ClassBalance classBalance) =>
        new(data.StatBonus, data.HitConditions, classBalance, rules);
}
