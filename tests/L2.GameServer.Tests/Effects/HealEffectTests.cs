using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The instant restores. The tests use a static skill, whose heal is its power with no magic attack and no critical, so each amount is exact; the random
/// magic critical of a magic heal is not in them.
/// </summary>
public sealed class HealEffectTests
{
    private readonly TargetWorld _world = new();

    /// <summary>A static skill with one effect: a heal, a CP heal, an MP heal, and so on, with the given power.</summary>
    private static Skill StaticSkill(string effect, string power, int magicLevel = 0) =>
        HandlerFixtures.WithGeneral(
            1,
            [HandlerFixtures.Effect(effect, 0, ("power", power))],
            ("isMagic", "2"),
            ("magicLevel", magicLevel.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("targetType", "ONE"));

    [Fact]
    public void A_heal_restores_its_power_to_a_hurt_target()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentHp = 100;

        StaticSkill("Heal", "50").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().Be(150);
    }

    [Fact]
    public void A_heal_stops_at_the_maximum_the_target_can_recover_to()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentHp = target.MaxRecoverableHp - 10;

        StaticSkill("Heal", "50").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().Be(target.MaxRecoverableHp);
    }

    [Fact]
    public void A_heal_does_nothing_to_a_dead_target()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.Die();

        StaticSkill("Heal", "50").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().Be(0, "a dead target is not raised by a heal, and its HP stays where its death left it");
    }

    [Fact]
    public void A_CP_heal_restores_CP_up_to_the_recoverable_maximum()
    {
        var caster = _world.Player("Caster");
        var target = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), "Hurt");
        target.CurrentCp = 0;

        StaticSkill("CpHeal", "30").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentCp.Should().Be(Math.Min(30, target.MaxRecoverableCp));
    }

    [Fact]
    public void An_MP_heal_restores_its_power_through_the_charge_function_unless_the_skill_is_static()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentMp = 10;

        StaticSkill("ManaHeal", "40").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentMp.Should().Be(50);
    }

    [Fact]
    public void An_MP_heal_by_level_gives_eighty_per_cent_six_levels_into_the_difference()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentMp = 0;

        // The monster is level 40 and the skill is level 33: a difference of 7, which keeps 80 per cent of the restore.
        StaticSkill("ManaHealByLevel", "100", magicLevel: 33).ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentMp.Should().BeApproximately(80, 0.0001);
    }

    [Fact]
    public void An_MP_heal_by_level_gives_nothing_fifteen_levels_into_the_difference()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentMp = 0;

        StaticSkill("ManaHealByLevel", "100", magicLevel: 25).ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentMp.Should().Be(0);
    }

    [Fact]
    public void An_HP_by_level_heal_restores_the_caster_and_not_the_target()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        caster.CurrentHp = caster.MaxHp - 30;
        target.CurrentHp = 100;

        StaticSkill("HpByLevel", "100").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        caster.CurrentHp.Should().Be(caster.MaxHp, "the restore stops at the maximum of the caster");
        target.CurrentHp.Should().Be(100, "the reference's HpByLevel acts on the effector");
    }

    /// <summary>A continuous skill with one over-time restore: two ticks of 1.332 each, with the given power, lasting three seconds.</summary>
    private static Skill OverTime(string effect) =>
        HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect(effect, 2, ("power", "10"))], ("operateType", "A2"), ("targetType", "ONE"));

    [Fact]
    public void A_percentage_heal_restores_its_share_of_the_maximum_HP()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentHp = 1;

        StaticSkill("HealPercent", "50").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.CurrentHp.Should().BeApproximately(Math.Min(1 + (target.MaxHp * 0.5), target.MaxRecoverableHp), 0.0001);
    }

    [Fact]
    public void A_percentage_CP_heal_and_MP_heal_restore_up_to_the_recoverable_maximum()
    {
        var caster = _world.Player("Caster");
        var player = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), "Hurt");
        var monster = _world.Monster(0, 0);
        player.CurrentCp = 0;
        monster.CurrentMp = 0;

        StaticSkill("CpHealPercent", "100").ApplyEffects(caster, player, instant: true, abnormalTime: 0);
        StaticSkill("ManaHealPercent", "100").ApplyEffects(caster, monster, instant: true, abnormalTime: 0);

        player.CurrentCp.Should().Be(Math.Min(player.MaxCp, player.MaxRecoverableCp));
        monster.CurrentMp.Should().Be(Math.Min(monster.MaxMp, monster.MaxRecoverableMp));
    }

    [Fact]
    public void A_heal_over_time_restores_its_power_times_its_ticks_at_each_tick()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentHp = 100;

        OverTime("HealOverTime").ApplyEffects(caster, target, instant: false, abnormalTime: 3);
        for (var step = 0; step < 30; step++)
        {
            _world.Step();
        }

        // Two ticks of 1.332 each restore 10 times 1.332, which is 13.32 at a tick.
        (target.CurrentHp - 100).Should().BeApproximately(26.64, 0.01);
    }

    [Fact]
    public void A_CP_heal_over_time_and_an_MP_heal_over_time_restore_their_power_at_each_tick()
    {
        var caster = _world.Player("Caster");
        var player = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), "Hurt");
        var monster = _world.Monster(0, 0);
        player.CurrentCp = 0;
        monster.CurrentMp = 0;

        OverTime("CpHealOverTime").ApplyEffects(caster, player, instant: false, abnormalTime: 3);
        OverTime("ManaHealOverTime").ApplyEffects(caster, monster, instant: false, abnormalTime: 3);
        for (var step = 0; step < 30; step++)
        {
            _world.Step();
        }

        player.CurrentCp.Should().BeApproximately(26.64, 0.01);
        monster.CurrentMp.Should().BeApproximately(26.64, 0.01);
    }

    [Fact]
    public void An_MP_heal_over_time_leaves_a_target_that_is_already_full_alone()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentMp = target.MaxRecoverableMp;
        var full = target.CurrentMp;

        OverTime("ManaHealOverTime").ApplyEffects(caster, target, instant: false, abnormalTime: 3);
        for (var step = 0; step < 30; step++)
        {
            _world.Step();
        }

        target.CurrentMp.Should().Be(full, "a full target is not set, as the reference does not set it");
    }
}
