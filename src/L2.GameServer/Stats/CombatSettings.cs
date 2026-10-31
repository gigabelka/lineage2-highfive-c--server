#nullable enable
using L2.Commons.Config;
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

/// <summary>The combat settings the game half reads from the configuration: the formula settings and the class multipliers.</summary>
/// <param name="Rules">The settings of <c>Player.ini</c>, <c>NPC.ini</c> and <c>General.ini</c> that the formulas read.</param>
/// <param name="ClassBalance">The class multipliers of <c>Custom/ClassBalance.ini</c>.</param>
public sealed record CombatSettings(CombatRules Rules, ClassBalance ClassBalance)
{
    /// <summary>Reads the settings from the four files of the configuration.</summary>
    public static CombatSettings From(IniConfigReader player, IniConfigReader npc, IniConfigReader general, IniConfigReader classBalance) =>
        new(CombatRules.From(player, npc, general), ClassBalance.From(classBalance));
}
