using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Stats;

/// <summary>
/// The statistics of a monster and of a fighter, with the numbers the reference's curves give. The test datapack gives every characteristic the
/// multiplier 1 + value / 64, and a level-one character a level modifier of 0.90; a monster of level 40 has a level modifier of 1.29, and its
/// characteristics are all zero, so its multipliers are 1.
/// </summary>
public sealed class CreatureStatsTests
{
    private const double FighterLevelMod = 0.9;
    private const double MonsterLevelMod = 1.29;

    [Fact]
    public void A_monster_has_its_template_vitals_and_the_level_modifier_on_its_attack_and_defence()
    {
        var (_, monster) = Monster();

        monster.MaxHp.Should().Be(1000);
        monster.MaxMp.Should().Be(500);
        monster.PAtk(null).Should().BeApproximately(150 * MonsterLevelMod, 1e-9);
        monster.MAtk(null, null).Should().BeApproximately(120 * MonsterLevelMod * MonsterLevelMod, 1e-9);
        monster.PDef(null).Should().BeApproximately(150 * MonsterLevelMod, 1e-9);
        monster.MDef(null, null).Should().BeApproximately(100 * MonsterLevelMod, 1e-9);
    }

    [Fact]
    public void A_monster_has_its_template_speeds_and_the_attack_speeds_of_its_template()
    {
        var (_, monster) = Monster();

        monster.PAtkSpd.Should().Be(253);
        monster.MAtkSpd.Should().Be(333, "the reference's default magical attack speed");
        monster.WalkSpeed.Should().Be(80);
        monster.RunSpeed.Should().Be(174);
        monster.MoveSpeed.Should().Be(80, "a monster that is not running walks");
    }

    [Fact]
    public void A_monster_has_its_level_as_its_accuracy_evasion_and_critical_rate_with_no_characteristics()
    {
        var (_, monster) = Monster();

        monster.Accuracy.Should().Be(40, "the square root of zero times six, plus the level");
        monster.EvasionRate(null).Should().Be(40);
        monster.CriticalHit(null, null).Should().Be(40, "a critical rate of 4, on the scale of 1000 and times ten");
    }

    [Fact]
    public void A_fighter_has_the_vitals_of_its_level_times_its_constitution_and_mentality()
    {
        var player = PlayerFixtures.Create(WorldFixture.Create().Registry, 2, "Fighter");

        player.MaxHp.Should().Be(151, "100 HP times the constitution of 33, which is 1 + 33 / 64");
        player.MaxMp.Should().Be(73, "50 MP times the mentality of 30");
        player.MaxCp.Should().Be(90, "60 CP times the constitution of 33");
    }

    [Fact]
    public void A_fighter_has_its_characteristics_and_the_curves_of_its_attack_and_defence()
    {
        var player = PlayerFixtures.Create(WorldFixture.Create().Registry, 3, "Fighter");

        (player.Strength, player.Dexterity, player.Constitution, player.Intelligence, player.Wittiness, player.Mentality)
            .Should().Be((40, 30, 33, 21, 11, 30));
        player.PAtk(null).Should().BeApproximately(4 * (1 + 40 / 64.0) * FighterLevelMod, 1e-9, "the class attack, times strength and the level modifier");
        player.MAtk(null, null).Should().BeApproximately(6 * Math.Pow(1 + 21 / 64.0, 2) * Math.Pow(FighterLevelMod, 2), 1e-9);
        player.PDef(null).Should().BeApproximately(80 * FighterLevelMod, 1e-9, "the body's defence with nothing worn");
        player.MDef(null, null).Should().BeApproximately(41 * (1 + 30 / 64.0) * FighterLevelMod, 1e-9);
    }

    [Fact]
    public void A_fighter_has_the_attack_speeds_accuracy_evasion_and_critical_rate_of_its_characteristics()
    {
        var player = PlayerFixtures.Create(WorldFixture.Create().Registry, 4, "Fighter");

        player.PAtkSpd.Should().Be(441, "300 times dexterity 30, rounded half up");
        player.MAtkSpd.Should().Be(390, "333 times wit 11, truncated");
        player.Accuracy.Should().Be(34, "the square root of dexterity 30 times six, plus the level of one");
        player.EvasionRate(null).Should().Be(34);
        player.CriticalHit(null, null).Should().Be(59, "a rate of 4 times dexterity 30 times ten, rounded half up");
    }

    [Fact]
    public void A_fighter_walks_and_runs_at_its_template_speeds_times_its_dexterity()
    {
        var player = PlayerFixtures.Create(WorldFixture.Create().Registry, 5, "Fighter");

        player.WalkSpeed.Should().BeApproximately(85 * (1 + 30 / 64.0), 1e-9);
        player.RunSpeed.Should().BeApproximately(122 * (1 + 30 / 64.0), 1e-9);
        player.MoveSpeed.Should().Be(player.WalkSpeed, "a character starts walking");
        player.IsRunning = true;
        player.MoveSpeed.Should().Be(player.RunSpeed);
    }

    [Fact]
    public void A_fighter_with_no_weapon_attacks_at_the_template_range()
    {
        var player = PlayerFixtures.Create(WorldFixture.Create().Registry, 6, "Fighter");

        player.PhysicalAttackRange.Should().Be(40);
    }

    [Fact]
    public void A_function_can_take_a_statistic_below_one_and_the_chain_holds_it_at_one()
    {
        var (_, monster) = Monster();
        monster.Stats.AddFunc(new AddFunc(Stat.PowerAttack, 30, null, -10_000, null));
        monster.Stats.AddFunc(new AddFunc(Stat.MaxHp, 30, null, -5_000, null));

        monster.PAtk(null).Should().Be(1, "an attack below one is held at one, as the reference does");
        monster.MaxHp.Should().Be(1);
    }

    [Fact]
    public void A_statistic_outside_the_clamp_list_keeps_a_negative_value()
    {
        var (_, monster) = Monster();
        monster.Stats.AddFunc(new AddFunc(Stat.EvasionRate, 30, null, -1_000, null));

        monster.EvasionRate(null).Should().Be(-960, "evasion is not in the list of statistics that are held at one");
    }

    [Fact]
    public void Removing_the_functions_of_an_owner_brings_the_statistic_back()
    {
        var (_, monster) = Monster();
        var owner = new object();
        monster.Stats.AddFunc(new MulFunc(Stat.PowerAttack, 20, owner, 2, null));
        monster.PAtk(null).Should().BeApproximately(2 * 150 * MonsterLevelMod, 1e-9);

        monster.Stats.RemoveOwner(owner).Should().Equal(Stat.PowerAttack);

        monster.PAtk(null).Should().BeApproximately(150 * MonsterLevelMod, 1e-9);
    }

    [Fact]
    public void A_raid_boss_has_the_raid_multiplier_on_its_attack()
    {
        var registry = WorldFixture.Create(combat: TestCombat.With(rules => rules with { RaidPAttackMultiplier = 2.0 })).Registry;
        var raid = new TestMonster(registry, 7, NpcFixtures.Template(29001, type: "RaidBoss"));

        raid.IsRaid.Should().BeTrue();
        raid.PAtk(null).Should().BeApproximately(2 * 150 * MonsterLevelMod, 1e-9);
    }

    private static (WorldRegistry Registry, TestMonster Monster) Monster()
    {
        var registry = WorldFixture.Create().Registry;
        return (registry, new TestMonster(registry, 1, NpcFixtures.Template(20583)));
    }
}
