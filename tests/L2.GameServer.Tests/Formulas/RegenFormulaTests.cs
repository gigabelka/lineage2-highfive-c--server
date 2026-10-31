using FluentAssertions;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.FormulaTests;

/// <summary>
/// The regeneration of a monster and of a fighter. The fighter is level one, with CON 33, MEN 30 and the level-one regeneration of the test datapack:
/// HP 2.0, MP 1.0 and CP 2.0. Its posture multiplies by 1.1 when it stands, 1 when it walks and 0.7 when it runs.
/// </summary>
public sealed class RegenFormulaTests
{
    [Fact]
    public void A_monster_regenerates_its_template_rate_times_the_monster_multiplier()
    {
        var registry = WorldFixture.Create().Registry;
        var monster = new TestMonster(registry, 1, NpcFixtures.Template(20583));

        Formulas.CalcHpRegen(monster).Should().BeApproximately(4.5, 1e-9, "no level modifier and no characteristic for a monster");
    }

    [Fact]
    public void A_raid_boss_regenerates_with_the_raid_multiplier()
    {
        var registry = WorldFixture.Create(combat: TestCombat.With(rules => rules with { RaidHpRegenMultiplier = 2.0 })).Registry;
        var raid = new TestMonster(registry, 2, NpcFixtures.Template(29001, type: "RaidBoss"));

        Formulas.CalcHpRegen(raid).Should().BeApproximately(9.0, 1e-9);
    }

    [Fact]
    public void A_standing_fighter_regenerates_its_hp_by_its_level_constitution_and_the_standing_posture()
    {
        var player = PlayerFixtures.Create(WorldFixture.Create().Registry, 3, "Fighter");

        Formulas.CalcHpRegen(player).Should().BeApproximately(2.0 * 0.9 * (1 + 33 / 64.0) * 1.1, 1e-9);
    }

    [Fact]
    public void A_walking_fighter_has_no_posture_bonus_and_a_running_one_has_the_running_penalty()
    {
        var registry = WorldFixture.Create().Registry;
        var walker = PlayerFixtures.Create(registry, 4, "Walker");
        var runner = PlayerFixtures.Create(registry, 5, "Runner");
        var baseHp = 2.0 * 0.9 * (1 + 33 / 64.0);

        walker.MoveToLocation(walker.X + 500, walker.Y, walker.Z).Should().BeTrue();
        runner.IsRunning = true;
        runner.MoveToLocation(runner.X + 500, runner.Y, runner.Z).Should().BeTrue();

        Formulas.CalcHpRegen(walker).Should().BeApproximately(baseHp, 1e-9);
        Formulas.CalcHpRegen(runner).Should().BeApproximately(baseHp * 0.7, 1e-9);
    }

    [Fact]
    public void A_standing_fighter_regenerates_its_mp_by_its_mentality()
    {
        var player = PlayerFixtures.Create(WorldFixture.Create().Registry, 6, "Fighter");

        Formulas.CalcMpRegen(player).Should().BeApproximately(1.0 * 0.9 * (1 + 30 / 64.0) * 1.1, 1e-9);
    }

    [Fact]
    public void A_standing_fighter_regenerates_its_cp_by_its_constitution_and_the_posture_alone()
    {
        var player = PlayerFixtures.Create(WorldFixture.Create().Registry, 7, "Fighter");

        Formulas.CalcCpRegen(player).Should().BeApproximately(2.0 * 0.9 * (1 + 33 / 64.0) * 1.1, 1e-9);
    }

    [Fact]
    public void The_regeneration_tick_is_three_seconds()
    {
        Formulas.HpRegeneratePeriod.Should().Be(3000);
    }
}
