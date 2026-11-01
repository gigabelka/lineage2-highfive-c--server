using FluentAssertions;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The damage effects. The formulas draw a random critical, so the instant attacks are checked for their direction and their relation, not for a value: a
/// landed attack takes HP from the target, a drain gives half of what it takes, and a dead caster deals nothing. The damage over time is exact, because it has
/// no roll. The magic failure of the reference's rules is a roll of its own, so the tests switch it off, and a magic attack always has its damage.
/// </summary>
public sealed class DamageEffectTests
{
    private readonly TargetWorld _world = new(TestCombat.With(rules => rules with { MagicFailures = false }));

    /// <summary>A monster with a full thousand HP, as a spawned monster would have.</summary>
    private TestMonster HurtableMonster()
    {
        var monster = _world.Monster(0, 0);
        monster.CurrentHp = 1000;
        return monster;
    }

    [Fact]
    public void A_magic_attack_takes_HP_from_the_target()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("MagicalDamage")], ("isMagic", "1"), ("power", "100"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().BeLessThan(1000);
    }

    [Fact]
    public void A_physical_attack_takes_HP_from_the_target()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("PhysicalDamage")], ("power", "100"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().BeLessThan(1000, "a physical skill with no evasion stat is never dodged");
    }

    [Fact]
    public void A_dead_caster_deals_no_magic_damage()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("MagicalDamage")], ("isMagic", "1"), ("power", "100"), ("targetType", "ONE"));
        caster.Die();

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().Be(1000);
    }

    [Fact]
    public void A_drain_gives_the_caster_its_power_times_the_damage_it_takes_from_the_target()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        // A power of 0.1 keeps the gain under the caster's maximum HP, which is about 150 at this level, so the cap does not hide the relation.
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("HpDrain", 0, ("power", "0.1"))], ("isMagic", "1"), ("power", "100"), ("targetType", "ONE"));
        caster.CurrentHp = 1;

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        var taken = 1000 - target.CurrentHp;
        taken.Should().BeGreaterThan(0);
        (caster.CurrentHp - 1).Should().BeApproximately(0.1 * taken, 0.000001);
    }

    [Fact]
    public void A_blow_that_always_rolls_takes_HP_from_the_target()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();

        // A blow chance of 200 keeps the roll of the blow above every value the random draw can give.
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("FatalBlow")], ("blowChance", "200"), ("power", "100"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().BeLessThan(1000);
    }

    [Fact]
    public void A_damage_over_time_takes_its_power_times_its_ticks_at_each_period_of_the_buff()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("DamOverTime", 2, ("power", "10"))], ("operateType", "A2"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 3);
        for (var step = 0; step < 30; step++)
        {
            _world.Step();
        }

        // Two ticks of 666 ms make 1332 ms, so the buff ticks on the 14th and the 27th game tick: two of 13.32 each, the 1.332 of the ticks being a float.
        (1000 - target.CurrentHp).Should().BeApproximately(26.64, 0.01);
    }

    [Fact]
    public void A_damage_over_time_stops_short_of_killing_unless_the_datapack_says_it_may()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("DamOverTime", 2, ("power", "100000"))], ("operateType", "A2"), ("targetType", "ONE"));
        target.CurrentHp = 50;

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 3);
        for (var step = 0; step < 21; step++)
        {
            _world.Step();
        }

        target.CurrentHp.Should().Be(1, "a damage that is more than the HP leaves the target at one point of HP");
        target.IsDead.Should().BeFalse();
    }

    [Fact]
    public void A_static_damage_takes_exactly_its_power()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("StaticDamage", 0, ("power", "250"))], ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().Be(750, "a static damage is not changed by the formulas");
    }

    [Fact]
    public void A_percentage_damage_over_time_takes_the_share_of_the_HP_the_target_has_at_each_tick()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("DamOverTimePercent", 2, ("power", "0.01"))], ("operateType", "A2"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 3);
        for (var step = 0; step < 30; step++)
        {
            _world.Step();
        }

        // Each of the two ticks of 1.332 takes 1.332 per cent of the HP the target has at the tick, so the second tick is taken from less HP than the first.
        var afterFirst = 1000 * (1 - (0.01 * 1.332));
        target.CurrentHp.Should().BeApproximately(afterFirst * (1 - (0.01 * 1.332)), 0.01);
    }

    [Fact]
    public void A_damage_over_time_to_the_MP_takes_its_power_times_its_ticks_from_the_MP()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentMp = 100;
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("ManaDamOverTime", 2, ("power", "10"))], ("operateType", "A2"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 3);
        for (var step = 0; step < 30; step++)
        {
            _world.Step();
        }

        target.CurrentMp.Should().BeApproximately(100 - 26.64, 0.01);
    }

    [Fact]
    public void A_magic_damage_to_the_MP_takes_MP_and_never_more_than_the_target_has()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("MagicalDamageMp")], ("isMagic", "1"), ("power", "1000"), ("targetType", "ONE"));

        // The effect rolls whether the magic affects the target, as the reference's does, so each try starts with the one point of MP again. A try that
        // takes the point is the one the test checks, and the MP never goes below zero on any try.
        var drained = false;
        for (var attempt = 0; attempt < 200 && !drained; attempt++)
        {
            target.CurrentMp = 1;
            skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);
            target.CurrentMp.Should().BeGreaterThanOrEqualTo(0, "the damage never takes more MP than the target has");
            drained = target.CurrentMp == 0;
        }

        drained.Should().BeTrue("the damage to the MP takes the one point of MP the target has, on one of its tries");
    }

    [Fact]
    public void A_percentage_CP_damage_takes_its_share_of_the_CP_of_a_character()
    {
        var caster = _world.Player("Caster");
        var target = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), "Hurt");
        target.CurrentCp = 200;
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("CpDamPercent", 0, ("power", "50"))], ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentCp.Should().Be(100, "half of the 200 CP is taken");
    }

    [Fact]
    public void A_physical_and_a_magic_soul_attack_take_HP_from_the_target_while_the_caster_has_no_soul()
    {
        var caster = _world.Player("Caster");
        var physical = HurtableMonster();
        var magical = HurtableMonster();
        var physicalSkill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("PhysicalSoulDamage")], ("power", "100"), ("targetType", "ONE"));
        var magicalSkill = HandlerFixtures.WithGeneral(2, [HandlerFixtures.Effect("MagicalSoulDamage")], ("isMagic", "1"), ("power", "100"), ("targetType", "ONE"));

        physicalSkill.ApplyEffects(caster, physical, instant: true, abnormalTime: 0);
        magicalSkill.ApplyEffects(caster, magical, instant: true, abnormalTime: 0);

        physical.CurrentHp.Should().BeLessThan(1000, "a physical skill with no evasion stat is never dodged");
        magical.CurrentHp.Should().BeLessThan(1000);
    }

    [Fact]
    public void A_lethal_strike_with_a_chance_that_always_rolls_leaves_a_monster_at_one_HP()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Lethal", 0, ("fullLethal", "100"))], ("magicLevel", "40"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().Be(1);
    }

    [Fact]
    public void A_lethal_strike_takes_a_character_to_one_HP_and_one_CP()
    {
        var caster = _world.Player("Caster");
        var target = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), "Hurt");
        target.CurrentHp = 50;
        target.CurrentCp = 50;
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Lethal", 0, ("fullLethal", "100"))], ("magicLevel", "40"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().Be(1);
        target.CurrentCp.Should().Be(1);
    }

    [Fact]
    public void A_half_lethal_strike_halves_the_HP_of_a_monster()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Lethal", 0, ("fullLethal", "0"), ("halfLethal", "100"))], ("magicLevel", "40"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().Be(500);
    }

    [Fact]
    public void A_lethal_strike_does_nothing_to_a_target_more_than_six_levels_above_its_skill()
    {
        var caster = _world.Player("Caster");
        var target = HurtableMonster();
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Lethal", 0, ("fullLethal", "100"))], ("magicLevel", "1"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().Be(1000, "the monster is level 40, which is more than six levels above a skill of level 1");
    }

    [Fact]
    public void A_lethal_strike_does_not_reach_a_raid_boss()
    {
        var caster = _world.Player("Caster");
        var raid = new TestMonster(_world.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583, 40, "RaidBoss"));
        raid.SpawnMe(10, 0, 0);
        raid.CurrentHp = 1000;
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Lethal", 0, ("fullLethal", "100"))], ("magicLevel", "40"), ("targetType", "ONE"));

        skill.ApplyEffects(caster, raid, instant: true, abnormalTime: 0);

        raid.CurrentHp.Should().Be(1000, "a raid boss cannot be left at a sliver of its HP");
    }
}
