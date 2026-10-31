using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.FormulaTests;

/// <summary>
/// The chance and duration formulas that have a fixed answer: the hit chance, the shields, the speeds, the elements and traits, the effect durations and
/// the rules that decide without a roll. A formula that rolls is checked through the part of it that does not roll.
/// </summary>
public sealed class ChanceFormulaTests
{
    [Fact]
    public void The_hit_chance_is_80_plus_twice_accuracy_minus_evasion_times_ten_and_is_held_between_200_and_980()
    {
        Formulas.HitChance(accuracy: 34, evasion: 34, conditionBonus: 1.0).Should().Be(800);
        Formulas.HitChance(accuracy: 100, evasion: 0, conditionBonus: 1.0).Should().Be(980, "the ceiling of 98 per cent");
        Formulas.HitChance(accuracy: 0, evasion: 100, conditionBonus: 1.0).Should().Be(200, "the floor of 20 per cent");
        Formulas.HitChance(accuracy: 34, evasion: 34, conditionBonus: 1.1).Should().Be(880, "the place bonus of 10 per cent");
    }

    [Fact]
    public void A_fighter_against_a_monster_of_level_40_hits_at_680_of_1000()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 1, "Fighter");
        var monster = new TestMonster(registry, 2, NpcFixtures.Template(20583));

        Formulas.HitChance(fighter.Accuracy, monster.EvasionRate(fighter), 1.0).Should().Be(680, "accuracy 34 against evasion 40");
    }

    [Fact]
    public void A_target_with_no_shield_is_never_blocked()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 3, "Fighter");
        var monster = new TestMonster(registry, 4, NpcFixtures.Template(20583));

        Formulas.CalcShldUse(fighter, monster, null).Should().Be(ShieldDefence.Failed);
    }

    [Fact]
    public void A_skill_that_ignores_shields_is_never_blocked()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 5, "Fighter");
        var monster = new TestMonster(registry, 6, NpcFixtures.Template(20583));

        Formulas.CalcShldUse(fighter, monster, new FakeSkill { IgnoreShield = true }).Should().Be(ShieldDefence.Failed);
    }

    [Fact]
    public void A_critical_roll_is_true_above_the_scale_and_false_at_zero()
    {
        Formulas.CalcMCrit(1000).Should().BeTrue("every roll below 1000 is below the rate");
        Formulas.CalcMCrit(0).Should().BeFalse("no roll is below zero");
    }

    [Fact]
    public void The_physical_attack_delay_is_2700_for_a_rate_under_two_and_470000_over_the_rate_otherwise()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 7, "Fighter");

        Formulas.CalcPAtkSpd(fighter, fighter, 1.5).Should().Be(2700);
        Formulas.CalcPAtkSpd(fighter, fighter, 470).Should().Be(1000);
    }

    [Fact]
    public void A_casting_time_is_the_skill_time_over_the_speed_times_333_for_magic_and_300_for_the_rest()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 8, "Fighter");

        Formulas.CalcAtkSpd(fighter, new FakeSkill { IsMagic = true }, 333).Should().Be(284, "333 over the magical speed of 390, times 333");
        Formulas.CalcAtkSpd(fighter, new FakeSkill(), 300).Should().Be(204, "300 over the physical speed of 441, times 300");
    }

    [Fact]
    public void The_level_bonus_is_the_skill_bonus_times_the_level_difference_as_fractions_of_a_hundred()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 9, "Fighter");
        var monster = new TestMonster(registry, 10, NpcFixtures.Template(20583));

        Formulas.CalcLvlBonusMod(fighter, monster, new FakeSkill { LvlBonusRate = 10 }).Should().BeApproximately(1.1 * 0.61, 1e-9);
    }

    [Fact]
    public void A_physical_skill_is_never_evaded_by_a_magic_skill_or_a_debuff()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 11, "Fighter");
        var monster = new TestMonster(registry, 12, NpcFixtures.Template(20583));

        Formulas.CalcPhysicalSkillEvasion(fighter, monster, new FakeSkill { IsMagic = true }).Should().BeFalse();
        Formulas.CalcPhysicalSkillEvasion(fighter, monster, new FakeSkill { IsDebuff = true }).Should().BeFalse();
    }

    [Fact]
    public void An_attribute_is_one_when_neither_side_has_a_power_or_a_resistance()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 13, "Fighter");
        var monster = new TestMonster(registry, 14, NpcFixtures.Template(20583));

        Formulas.CalcAttributeBonus(fighter, monster, null).Should().Be(1);
    }

    [Fact]
    public void An_attack_element_that_beats_the_resistance_by_a_hundred_is_worth_one_point_zero_nine_five_seven()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 15, "Fighter");
        var monster = new TestMonster(registry, 16, NpcFixtures.Template(20583));
        fighter.Stats.AddFunc(new SetFunc(Stat.FirePower, 0, null, 100, null));

        // 1.025 plus the square root of 100 cubed over two, times 0.0001.
        Formulas.CalcAttributeBonus(fighter, monster, null).Should().BeApproximately(1.025 + (Math.Sqrt(1_000_000 / 2.0) * 0.0001), 1e-9);
    }

    [Fact]
    public void An_attack_element_that_loses_to_a_resistance_of_two_hundred_is_worth_zero_seven_seven_five()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 17, "Fighter");
        var monster = new TestMonster(registry, 18, NpcFixtures.Template(20583));
        monster.Stats.AddFunc(new SetFunc(Stat.FireRes, 0, null, 200, null));

        // The difference is minus 200: 0.975 minus the square root of 200 cubed over two, times 0.0001, which is 0.2, and the floor of 0.75 is not reached.
        Formulas.CalcAttributeBonus(fighter, monster, new FakeSkill { Element = Elements.Fire }).Should().BeApproximately(0.775, 1e-9);
    }

    [Fact]
    public void A_trait_that_is_neither_weapon_nor_weakness_is_one_and_a_resistance_is_one_when_it_is_not_ignored_either()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 19, "Fighter");
        var monster = new TestMonster(registry, 20, NpcFixtures.Template(20583));

        Formulas.CalcGeneralTraitBonus(fighter, monster, TraitType.None, ignoreResistance: false).Should().Be(1);
        Formulas.CalcGeneralTraitBonus(fighter, monster, TraitType.Poison, ignoreResistance: false).Should().Be(1, "both sides have the trait at one");
        Formulas.CalcGeneralTraitBonus(fighter, monster, TraitType.Poison, ignoreResistance: true).Should().Be(1);
        Formulas.CalcWeaponTraitBonus(fighter, monster).Should().Be(1);
        Formulas.CalcAttackTraitBonus(fighter, monster).Should().Be(1);
    }

    [Fact]
    public void A_passive_or_toggle_skill_lasts_for_ever_and_a_skill_without_a_time_keeps_its_time()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 21, "Fighter");
        var monster = new TestMonster(registry, 22, NpcFixtures.Template(20583));

        Formulas.CalcEffectAbnormalTime(fighter, monster, new FakeSkill { IsPassive = true, AbnormalTime = 30 }).Should().Be(-1);
        Formulas.CalcEffectAbnormalTime(fighter, monster, new FakeSkill { IsToggle = true, AbnormalTime = 30 }).Should().Be(-1);
        Formulas.CalcEffectAbnormalTime(null, monster, new FakeSkill { AbnormalTime = 30 }).Should().Be(30);
    }

    [Fact]
    public void A_debuff_duration_is_shortened_by_the_level_gap_and_never_below_half()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 23, "Fighter");
        var monster = new TestMonster(registry, 24, NpcFixtures.Template(20583));
        var debuff = new FakeSkill { IsDebuff = true, AbnormalTime = 30, BasicProperty = BaseStat.Strength };

        // 30 times the level factor of 1 + (1 - 40) / 100, which is 0.61: 18.3, rounded up.
        Formulas.CalcEffectAbnormalTime(fighter, monster, debuff).Should().Be(19);
    }

    [Fact]
    public void A_debuff_with_immunity_on_the_target_never_lands()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 25, "Fighter");
        var monster = new TestMonster(registry, 26, NpcFixtures.Template(20583));
        monster.Stats.AddFunc(new SetFunc(Stat.DebuffImmunity, 0, null, 1, null));

        Formulas.CalcEffectSuccess(fighter, monster, new FakeSkill { IsDebuff = true }).Should().BeFalse();
    }

    [Fact]
    public void An_effect_without_an_activation_rate_always_lands()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 27, "Fighter");
        var monster = new TestMonster(registry, 28, NpcFixtures.Template(20583));

        Formulas.CalcEffectSuccess(fighter, monster, new FakeSkill { ActivateRate = -1, BasicProperty = BaseStat.Strength }).Should().BeTrue();
        Formulas.CalcEffectSuccess(fighter, monster, new FakeSkill { ActivateRate = 100, BasicProperty = BaseStat.Strength }).Should().BeTrue("above 99 always lands");
    }

    [Fact]
    public void A_magic_skill_with_no_power_always_hits_and_a_skill_with_no_debuff_is_never_reflected()
    {
        var registry = WorldFixture.Create().Registry;
        var fighter = PlayerFixtures.Create(registry, 29, "Fighter");
        var monster = new TestMonster(registry, 30, NpcFixtures.Template(20583));

        Formulas.CalcMagicSuccess(fighter, monster, new FakeSkill { Power = -1, IsMagic = true }).Should().BeTrue();
        Formulas.CalcBuffDebuffReflection(monster, new FakeSkill()).Should().BeFalse();
    }

    [Fact]
    public void A_skill_mastery_never_procs_for_a_monster()
    {
        var registry = WorldFixture.Create().Registry;
        var monster = new TestMonster(registry, 31, NpcFixtures.Template(20583));

        Formulas.CalcSkillMastery(monster, new FakeSkill()).Should().BeFalse();
    }

    [Fact]
    public void A_resurrection_restores_the_base_times_the_casters_wit_but_no_more_than_twenty_above_it_and_no_more_than_ninety()
    {
        var registry = WorldFixture.Create().Registry;
        var caster = PlayerFixtures.Create(registry, 32, "Priest");

        Formulas.CalculateSkillResurrectRestorePercent(0, caster).Should().Be(0);
        Formulas.CalculateSkillResurrectRestorePercent(100, caster).Should().Be(100);
        Formulas.CalculateSkillResurrectRestorePercent(60, caster).Should().BeApproximately(60 * (1 + 11 / 64.0), 1e-9);
        Formulas.CalculateSkillResurrectRestorePercent(85, caster).Should().Be(90);
        Formulas.CalculateSkillResurrectRestorePercent(60, null).Should().Be(60, "a missing caster has the multiplier 1");
    }
}
