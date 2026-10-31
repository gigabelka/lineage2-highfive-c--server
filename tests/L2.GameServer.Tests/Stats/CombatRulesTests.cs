using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Data;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Stats;

public sealed class CombatRulesTests
{
    [Fact]
    public void The_defaults_without_a_file_are_the_reference_defaults()
    {
        var rules = Read(player: "", npc: "", general: "");

        rules.HpRegenMultiplier.Should().Be(1.0);
        rules.MagicFailures.Should().BeTrue();
        rules.ShieldBlocks.Should().BeFalse();
        rules.PerfectShieldBlockRate.Should().Be(10);
        rules.CancelCast.Should().BeTrue("the reference's default cancel option is cast");
        rules.CancelBow.Should().BeFalse();
        rules.MinNpcLevelForDmgPenalty.Should().Be(78);
        rules.NpcDmgPenalty.Should().Equal(0.7f, 0.6f, 0.6f, 0.55f);
        rules.MaxPAtk.Should().Be(999999);
        rules.MaxMCritRate.Should().Be(200);
        rules.DistanceBowDamage.Should().BeFalse();
        rules.EnableFallingDamage.Should().BeTrue();
    }

    [Fact]
    public void A_cancel_option_of_all_turns_on_both_the_cast_and_the_bow_cancel()
    {
        var rules = Read(player: "AltGameCancelByHit = all", npc: "", general: "");

        rules.CancelCast.Should().BeTrue();
        rules.CancelBow.Should().BeTrue();
    }

    [Fact]
    public void The_regeneration_percentages_are_divided_by_a_hundred_as_the_reference_divides_them()
    {
        var rules = Read(player: "HpRegenMultiplier = 150", npc: "RaidHpRegenMultiplier = 200", general: "");

        rules.HpRegenMultiplier.Should().Be(1.5);
        rules.RaidHpRegenMultiplier.Should().Be(2.0);
    }

    [Fact]
    public void A_penalty_list_is_read_as_single_precision_floats()
    {
        var rules = Read(player: "", npc: "SkillChancePenaltyForLvLDifferences = 2.5, 3.0, 3.25, 3.5", general: "");

        rules.NpcSkillChancePenalty.Should().Equal(2.5f, 3.0f, 3.25f, 3.5f);
    }

    [Fact]
    public void A_penalty_list_with_a_value_that_is_not_a_number_is_refused()
    {
        var act = () => Read(player: "", npc: "DmgPenaltyForLvLDifferences = 0.7, many", general: "");

        act.Should().Throw<InvalidDataException>().WithMessage("*many*");
    }

    [Fact]
    public void A_penalty_step_past_the_table_takes_the_last_step()
    {
        float[] table = [0.8f, 0.7f, 0.65f];

        CombatRules.StepValue(table, 1).Should().Be(0.7f);
        CombatRules.StepValue(table, 9).Should().Be(0.65f, "every larger difference gets the last step");
    }

    [Fact]
    public void A_class_multiplier_is_one_for_a_class_the_file_does_not_name()
    {
        ClassBalance.Neutral.Multiplier(ClassBalanceKey.PvePhysicalAttackDamageMultipliers, 5).Should().Be(1f);
    }

    [Fact]
    public void The_class_multipliers_are_read_as_class_star_value_entries_separated_by_semicolons()
    {
        var balance = ClassBalance.From(IniConfigReader.Parse("PvePhysicalAttackDamageMultipliers = 5*1.5; 7*0.5"));

        balance.Multiplier(ClassBalanceKey.PvePhysicalAttackDamageMultipliers, 5).Should().Be(1.5f);
        balance.Multiplier(ClassBalanceKey.PvePhysicalAttackDamageMultipliers, 7).Should().Be(0.5f);
        balance.Multiplier(ClassBalanceKey.PvePhysicalAttackDamageMultipliers, 6).Should().Be(1f);
    }

    [Theory]
    [InlineData("PvePhysicalAttackDamageMultipliers = 5")]
    [InlineData("PvePhysicalAttackDamageMultipliers = 137*2")]
    [InlineData("PvePhysicalAttackDamageMultipliers = Warrior*2")]
    public void A_malformed_class_multiplier_is_refused_with_its_key(string line)
    {
        var act = () => ClassBalance.From(IniConfigReader.Parse(line));

        act.Should().Throw<InvalidDataException>().WithMessage("PvePhysicalAttackDamageMultipliers*");
    }

    [Fact]
    public void The_place_bonus_gives_the_attack_a_multiplier_from_its_place_and_the_night()
    {
        var bonus = TestDatapack.Shared.HitConditions;

        bonus.ConditionBonus(heightDifference: 0, isNight: false, isBehind: true, isInFront: false).Should().Be(1.1, "the back bonus of 10 per cent");
        bonus.ConditionBonus(heightDifference: 0, isNight: true, isBehind: true, isInFront: false).Should().Be(1.0, "the night bonus of minus 10 per cent takes it back");
        bonus.ConditionBonus(heightDifference: 60, isNight: false, isBehind: false, isInFront: false).Should().Be(1.08, "high, plus the side bonus of 5");
        bonus.ConditionBonus(heightDifference: -60, isNight: false, isBehind: false, isInFront: true).Should().Be(0.97, "low, plus the front bonus of nothing");
    }

    private static CombatRules Read(string player, string npc, string general) => CombatRules.From(
        IniConfigReader.Parse(player),
        IniConfigReader.Parse(npc),
        IniConfigReader.Parse(general));
}
