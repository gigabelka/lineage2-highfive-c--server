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
}
