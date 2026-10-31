using L2.Commons.Config;
using L2.GameServer.Data;
using L2.GameServer.Stats;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// The combat tables of the tests: the test datapack's tables, the reference's default settings, and no class multipliers. A test that needs another
/// setting builds its own <see cref="CombatRules"/> from the configuration text it wants.
/// </summary>
internal static class TestCombat
{
    private static readonly Lazy<CombatTables> Tables = new(() => CombatTables.From(
        TestDatapack.Shared,
        CombatRules.From(Defaults(), Defaults(), Defaults()),
        ClassBalance.Neutral));

    public static CombatTables Shared => Tables.Value;

    /// <summary>The shared tables with one rule changed, for a test that needs a setting the defaults do not give.</summary>
    public static CombatTables With(Func<CombatRules, CombatRules> change) => Shared with { Rules = change(Shared.Rules) };

    private static IniConfigReader Defaults() => IniConfigReader.Parse(string.Empty);
}
