using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.FormulaTests;

/// <summary>
/// The damage formulas with exact numbers. The attacker is a fighter with a sword in its hand: its attack is 4 times 1.625 times the level modifier of
/// 0.90, which is 5.85, and its weapon random damage is zero, so the formulas are exact. The target is a monster of level 40 with physical defence 150,
/// 150 times its level modifier of 1.29, which is 193.5, and it stands in front of the attacker, which is a proximity of 1.0.
/// </summary>
public sealed class DamageFormulaTests
{
    private const double Attack = 4 * 1.625 * 0.9;
    private const double MonsterDefence = 150 * 1.29;

    [Fact]
    public void A_front_auto_attack_is_76_times_the_attack_over_the_defence()
    {
        var (attacker, target) = Fight();

        Formulas.CalcPhysDam(attacker, target, null, ShieldDefence.Failed, crit: false, ss: false)
            .Should().BeApproximately(76 * Attack / MonsterDefence, 1e-9);
    }

    [Fact]
    public void A_soulshot_doubles_the_attack_before_the_defence()
    {
        var (attacker, target) = Fight();

        Formulas.CalcPhysDam(attacker, target, null, ShieldDefence.Failed, crit: false, ss: true)
            .Should().BeApproximately(76 * (2 * Attack) / MonsterDefence, 1e-9);
    }

    [Fact]
    public void A_critical_attack_is_twice_the_normal_damage_at_the_same_defence()
    {
        var (attacker, target) = Fight();

        Formulas.CalcPhysDam(attacker, target, null, ShieldDefence.Failed, crit: true, ss: false)
            .Should().BeApproximately(2 * 76 * Attack / MonsterDefence, 1e-9, "the critical multiplier is 2 times the normal rate, with no critical additions");
    }

    [Fact]
    public void An_attack_from_behind_is_worth_one_point_two_times_and_from_the_side_one_point_one()
    {
        var (attacker, target) = Fight(targetHeading: 0);
        var behind = Formulas.CalcPhysDam(attacker, target, null, ShieldDefence.Failed, crit: false, ss: false);
        target.SetHeading(0x4000);
        var side = Formulas.CalcPhysDam(attacker, target, null, ShieldDefence.Failed, crit: false, ss: false);

        behind.Should().BeApproximately(76 * Attack * 1.2 / MonsterDefence, 1e-9);
        side.Should().BeApproximately(76 * Attack * 1.1 / MonsterDefence, 1e-9);
    }

    [Fact]
    public void A_perfect_block_turns_the_physical_damage_into_one()
    {
        var (attacker, target) = Fight();

        Formulas.CalcPhysDam(attacker, target, null, ShieldDefence.PerfectBlock, crit: true, ss: true).Should().Be(1);
    }

    [Fact]
    public void A_shield_adds_its_defence_when_shield_blocks_are_off_and_takes_it_from_the_damage_when_they_are_on()
    {
        var (attacker, target) = Fight();
        target.Stats.AddFunc(new SetFunc(Stat.ShieldDefence, 0, null, 50, null));

        Formulas.CalcPhysDam(attacker, target, null, ShieldDefence.Succeeded, crit: false, ss: false)
            .Should().BeApproximately(76 * Attack / (MonsterDefence + 50), 1e-9, "the shield adds to the defence");

        var blocking = Fight(combat: TestCombat.With(rules => rules with { ShieldBlocks = true }));
        blocking.Target.Stats.AddFunc(new SetFunc(Stat.ShieldDefence, 0, null, 50, null));
        Formulas.CalcPhysDam(blocking.Attacker, blocking.Target, null, ShieldDefence.Succeeded, crit: false, ss: false)
            .Should().Be(0, "with shield blocks on, the shield defence comes off the damage, which is then held at zero");
    }

    [Fact]
    public void A_damage_between_zero_and_one_is_raised_to_one()
    {
        var (attacker, target) = Fight();
        target.Stats.AddFunc(new SetFunc(Stat.PowerDefence, 0, null, 1_000_000, null));

        Formulas.CalcPhysDam(attacker, target, null, ShieldDefence.Failed, crit: false, ss: false).Should().Be(1);
    }

    [Fact]
    public void A_blow_is_77_times_the_power_and_the_attack_over_the_defence_and_a_soulshot_boosts_it_by_one_point_four_five_eight()
    {
        var (attacker, target) = Fight();
        var skill = new FakeSkill { Power = 100 };

        Formulas.CalcBlowDamage(attacker, target, skill, ShieldDefence.Failed, ss: false)
            .Should().BeApproximately(77 * (100 + Attack) / MonsterDefence, 1e-9);
        Formulas.CalcBlowDamage(attacker, target, skill, ShieldDefence.Failed, ss: true)
            .Should().BeApproximately(77 * (100 + (Attack * 1.458)) / MonsterDefence, 1e-9);
    }

    [Fact]
    public void A_backstab_has_the_same_base_as_a_blow_and_is_not_changed_by_the_weapon_trait()
    {
        var (attacker, target) = Fight();
        var skill = new FakeSkill { Power = 100 };

        Formulas.CalcBackstabDamage(attacker, target, skill, ShieldDefence.Failed, ss: false)
            .Should().BeApproximately(77 * (100 + Attack) / MonsterDefence, 1e-9);
    }

    [Fact]
    public void A_magic_hit_is_91_times_the_square_root_of_the_magical_attack_over_the_magical_defence_times_the_power()
    {
        var (attacker, target) = Fight(combat: NoMagicFailures());
        var skill = new FakeSkill { Power = 50, IsMagic = true };
        var mAtk = 6 * (1 + 21 / 64.0) * (1 + 21 / 64.0) * 0.9 * 0.9;
        var mDef = 100 * 1.29;

        Formulas.CalcMagicDam(attacker, target, skill, ShieldDefence.Failed, sps: false, bss: false, mcrit: false)
            .Should().BeApproximately(91 * Math.Sqrt(mAtk) / mDef * 50, 1e-9);
    }

    [Fact]
    public void A_blessed_spiritshot_is_four_times_the_magical_attack_and_a_spiritshot_two_times_before_the_square_root()
    {
        var (attacker, target) = Fight(combat: NoMagicFailures());
        var skill = new FakeSkill { Power = 50, IsMagic = true };
        var mAtk = 6 * (1 + 21 / 64.0) * (1 + 21 / 64.0) * 0.9 * 0.9;
        var mDef = 100 * 1.29;

        Formulas.CalcMagicDam(attacker, target, skill, ShieldDefence.Failed, sps: false, bss: true, mcrit: false)
            .Should().BeApproximately(91 * Math.Sqrt(mAtk * 4) / mDef * 50, 1e-9);
        Formulas.CalcMagicDam(attacker, target, skill, ShieldDefence.Failed, sps: true, bss: false, mcrit: false)
            .Should().BeApproximately(91 * Math.Sqrt(mAtk * 2) / mDef * 50, 1e-9);
    }

    [Fact]
    public void A_magical_critical_against_a_monster_is_three_times_the_damage()
    {
        var (attacker, target) = Fight(combat: NoMagicFailures());
        var skill = new FakeSkill { Power = 50, IsMagic = true };
        var normal = Formulas.CalcMagicDam(attacker, target, skill, ShieldDefence.Failed, sps: false, bss: false, mcrit: false);

        Formulas.CalcMagicDam(attacker, target, skill, ShieldDefence.Failed, sps: false, bss: false, mcrit: true)
            .Should().BeApproximately(3 * normal, 1e-9);
    }

    [Fact]
    public void A_mana_drain_is_the_magical_damage_with_the_target_maximum_mp_over_97_in_place_of_the_defence_term()
    {
        var (attacker, target) = Fight(combat: NoMagicFailures());
        var skill = new FakeSkill { Power = 50, IsMagic = true };
        var mAtk = 6 * (1 + 21 / 64.0) * (1 + 21 / 64.0) * 0.9 * 0.9;
        var mDef = 100 * 1.29;

        Formulas.CalcManaDam(attacker, target, skill, ShieldDefence.Failed, sps: false, bss: false, mcrit: false)
            .Should().BeApproximately(Math.Sqrt(mAtk) * 50 * (500 / 97.0) / mDef, 1e-9, "the target has 500 MP");
    }

    [Fact]
    public void A_target_with_vengeance_reflects_the_attack_at_ten_times_seventy_over_the_attackers_defence()
    {
        var (attacker, target) = Fight();
        target.Stats.AddFunc(new SetFunc(Stat.VengeanceSkillPhysicalDamage, 0, null, 100, null));
        var melee = new FakeSkill();

        var reflection = Formulas.CalcDamageReflected(attacker, target, melee, crit: false);

        reflection.Should().NotBeNull();
        reflection!.Value.Damage.Should().BeApproximately(MonsterDefence * 10 * 70 / (80 * 0.9), 1e-6, "the target's attack over the attacker's defence");
        reflection.Value.Hits.Should().Be(1);
        Formulas.CalcDamageReflected(attacker, target, melee, crit: true)!.Value.Hits.Should().Be(2, "a critical reflects twice");
    }

    [Fact]
    public void A_magic_or_a_long_range_skill_is_never_reflected()
    {
        var (attacker, target) = Fight();
        target.Stats.AddFunc(new SetFunc(Stat.VengeanceSkillPhysicalDamage, 0, null, 100, null));

        Formulas.CalcDamageReflected(attacker, target, new FakeSkill { IsMagic = true }, crit: false).Should().BeNull();
        Formulas.CalcDamageReflected(attacker, target, new FakeSkill { CastRange = 500 }, crit: false).Should().BeNull();
    }

    [Fact]
    public void A_fall_is_the_fall_height_times_the_maximum_hp_over_a_thousand_when_falling_damage_is_on()
    {
        var registry = WorldFixture.Create().Registry;
        var monster = new TestMonster(registry, 3, NpcFixtures.Template(20583));

        Formulas.CalcFallDam(monster, 1000).Should().Be(1000, "1000 times 1000 over 1000");
        Formulas.CalcFallDam(monster, -1).Should().Be(0, "a negative height does none");
    }

    [Fact]
    public void A_fighter_without_a_weapon_draws_its_random_damage_from_its_level_and_one_with_a_weapon_draws_none()
    {
        var registry = WorldFixture.Create().Registry;
        var bare = PlayerFixtures.Create(registry, 4, "Bare");
        var armed = PlayerFixtures.CreateWithSword(registry, 5, "Armed");

        for (var draw = 0; draw < 200; draw++)
        {
            bare.RandomDamageMultiplier().Should().BeInRange(0.94, 1.06, "5 plus the square root of level one is six per cent");
        }

        armed.RandomDamageMultiplier().Should().Be(1);
    }

    private static (Player Attacker, TestMonster Target) Fight(double targetHeading = 0x8000, CombatTables? combat = null)
    {
        var registry = WorldFixture.Create(combat: combat).Registry;
        var attacker = PlayerFixtures.CreateWithSword(registry, 1, "Attacker");
        var target = new TestMonster(registry, 2, NpcFixtures.Template(20583));
        attacker.SpawnMe(0, 0, 0);
        target.SpawnMe(100, 0, 0);
        target.SetHeading((int)targetHeading);
        return (attacker, target);
    }

    private static CombatTables NoMagicFailures() => TestCombat.With(rules => rules with { MagicFailures = false });
}
