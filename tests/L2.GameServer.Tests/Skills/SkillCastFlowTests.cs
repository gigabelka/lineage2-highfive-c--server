using FluentAssertions;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills;

/// <summary>
/// The casting of a skill, from its start to its landing, on the game tick. The skills are static heals or plain buffs, which have no roll, so each landing is
/// exact: the cast takes its hit time in ticks, the MP is spent at the start and at the landing, the reuse delay holds the next cast, and the target gets the
/// effect when the tick comes.
/// </summary>
public sealed class SkillCastFlowTests
{
    private readonly TargetWorld _world = new();

    /// <summary>A static heal of 50 on one target, which takes the given hit time in milliseconds: five ticks for 500.</summary>
    private static Skill StaticHeal(int id, params (string Name, string Value)[] extra) =>
        HandlerFixtures.WithGeneral(
            id,
            [HandlerFixtures.Effect("Heal", 0, ("power", "50"))],
            new[] { ("isMagic", "2"), ("targetType", "ONE"), ("hitTime", "500") }.Concat(extra).ToArray());

    [Fact]
    public void A_passive_is_never_cast_and_a_dead_caster_casts_nothing()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var passive = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Buff")], ("operateType", "P"), ("targetType", "SELF"));

        SkillCastFlow.Start(caster, passive, caster).Refusal.Should().Be(SkillCastRefusal.Passive);

        caster.Die();
        SkillCastFlow.Start(caster, StaticHeal(2), target).Refusal.Should().Be(SkillCastRefusal.Dead);
    }

    [Fact]
    public void A_cast_takes_its_initial_MP_at_the_start_and_the_rest_at_its_landing_on_its_tick()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var target = _world.Monster(0, 0);
        target.CurrentHp = 100;
        var skill = StaticHeal(1, ("mpInitialConsume", "3"), ("mpConsume", "10"));

        SkillCastFlow.Start(caster, skill, target).Started.Should().BeTrue();

        caster.CurrentMp.Should().Be(97, "the initial MP is spent when the cast starts");
        caster.IsCastingNow.Should().BeTrue();
        for (var step = 0; step < 4; step++)
        {
            _world.Step();
        }

        target.CurrentHp.Should().Be(100, "the skill lands on its fifth tick, and not before");
        caster.IsCastingNow.Should().BeTrue();

        _world.Step();

        target.CurrentHp.Should().Be(150);
        caster.CurrentMp.Should().Be(87, "the rest of the MP is spent when the skill lands");
        caster.IsCastingNow.Should().BeFalse();
    }

    [Fact]
    public void A_skill_in_its_reuse_delay_waits_until_the_delay_ends()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var target = _world.Monster(0, 0);
        var skill = StaticHeal(1, ("reuseDelay", "2000"));

        SkillCastFlow.Start(caster, skill, target).Started.Should().BeTrue();
        for (var step = 0; step < 19; step++)
        {
            _world.Step();
        }

        caster.IsSkillDisabled(skill).Should().BeTrue("a delay of 2000 ms is twenty ticks from the start");
        SkillCastFlow.Start(caster, skill, target).Refusal.Should().Be(SkillCastRefusal.Reuse);

        _world.Step();

        caster.IsSkillDisabled(skill).Should().BeFalse();
        SkillCastFlow.Start(caster, skill, target).Started.Should().BeTrue();
    }

    [Fact]
    public void A_second_cast_is_refused_while_the_first_is_under_way()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var target = _world.Monster(0, 0);
        SkillCastFlow.Start(caster, StaticHeal(1), target).Started.Should().BeTrue();

        SkillCastFlow.Start(caster, StaticHeal(2), target).Refusal.Should().Be(SkillCastRefusal.Busy);
    }

    [Fact]
    public void A_skill_asked_for_during_a_cast_is_refused_and_starts_when_the_cast_lands()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var target = _world.Monster(0, 0);
        target.CurrentHp = 100;
        var first = StaticHeal(1);
        var second = StaticHeal(2);
        SkillCastFlow.Start(caster, first, target).Started.Should().BeTrue();

        SkillCastFlow.Start(caster, second, target).Refusal.Should().Be(SkillCastRefusal.Busy, "the first cast is under way");
        caster.QueuedSkill.Should().BeSameAs(second, "the request waits for the first cast to land");

        for (var step = 0; step < 5; step++)
        {
            _world.Step();
        }

        target.CurrentHp.Should().Be(150, "the first skill landed on its tick");
        caster.Cast?.Skill.Should().BeSameAs(second, "the queued skill started when the first cast landed");
        caster.QueuedSkill.Should().BeNull("the queue is empty once it has started");
    }

    [Fact]
    public void Asking_for_the_skill_that_is_being_cast_again_is_refused_and_not_queued()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var target = _world.Monster(0, 0);
        var skill = StaticHeal(1);
        SkillCastFlow.Start(caster, skill, target).Started.Should().BeTrue();

        SkillCastFlow.Start(caster, skill, target).Refusal.Should().Be(SkillCastRefusal.Busy);

        caster.QueuedSkill.Should().BeNull("the same skill is not queued behind itself");
    }

    [Fact]
    public void An_aborted_cast_does_not_start_the_queued_skill()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var target = _world.Monster(0, 0);
        SkillCastFlow.Start(caster, StaticHeal(1), target).Started.Should().BeTrue();
        SkillCastFlow.Start(caster, StaticHeal(2), target).Refusal.Should().Be(SkillCastRefusal.Busy);

        caster.AbortCast();
        for (var step = 0; step < 6; step++)
        {
            _world.Step();
        }

        caster.IsCastingNow.Should().BeFalse("an aborted cast does not start the skill that waited behind it");
    }

    [Fact]
    public void A_target_beyond_the_cast_range_is_refused_and_nothing_is_spent()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var far = _world.Monster(1000, 0);
        var skill = StaticHeal(1, ("castRange", "100"), ("mpInitialConsume", "3"));

        SkillCastFlow.Start(caster, skill, far).Refusal.Should().Be(SkillCastRefusal.OutOfRange);
        caster.CurrentMp.Should().Be(100);
    }

    [Fact]
    public void A_one_target_skill_with_no_target_is_refused()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;

        SkillCastFlow.Start(caster, StaticHeal(1), target: null).Refusal.Should().Be(SkillCastRefusal.NoTarget);
    }

    [Fact]
    public void A_cast_with_too_little_MP_is_refused()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 5;
        var target = _world.Monster(0, 0);

        SkillCastFlow.Start(caster, StaticHeal(1, ("mpConsume", "10")), target).Refusal.Should().Be(SkillCastRefusal.NotEnoughMp);
    }

    [Fact]
    public void A_skill_whose_effect_has_no_handler_is_refused_before_anything_is_spent()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var target = _world.Monster(0, 0);
        var stub = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("DeleteHateOfMe")], ("isMagic", "2"), ("targetType", "ONE"), ("mpInitialConsume", "3"));

        var act = () => SkillCastFlow.Start(caster, stub, target);

        act.Should().Throw<NotSupportedException>().WithMessage("*DeleteHateOfMe*");
        caster.CurrentMp.Should().Be(100, "the stub is found before the MP is spent");
        caster.IsCastingNow.Should().BeFalse();
    }

    [Fact]
    public void A_channelling_skill_is_not_cast_as_one_hit()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var channel = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Buff")], ("operateType", "CA1"), ("targetType", "ONE"));

        var act = () => SkillCastFlow.Start(caster, channel, target);

        act.Should().Throw<NotSupportedException>().WithMessage("*channel*");
    }

    [Fact]
    public void A_toggle_that_runs_is_stopped_by_the_next_cast_of_it()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var toggle = HandlerFixtures.WithGeneral(
            1,
            [HandlerFixtures.Effect("Buff")],
            ("operateType", "T"), ("targetType", "SELF"), ("isMagic", "2"), ("hitTime", "500"));

        SkillCastFlow.Start(caster, toggle, caster).Started.Should().BeTrue();
        for (var step = 0; step < 5; step++)
        {
            _world.Step();
        }

        caster.Effects.IsAffectedBySkill(toggle.Id).Should().BeTrue("the toggle is on once its cast has landed");

        var again = SkillCastFlow.Start(caster, toggle, caster);

        again.Toggled.Should().BeTrue();
        caster.Effects.IsAffectedBySkill(toggle.Id).Should().BeFalse();
    }

    [Fact]
    public void The_cast_does_not_land_when_the_caster_has_too_little_MP_at_its_landing()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var target = _world.Monster(0, 0);
        target.CurrentHp = 100;
        SkillCastFlow.Start(caster, StaticHeal(1, ("mpConsume", "10")), target).Started.Should().BeTrue();

        caster.CurrentMp = 0;
        for (var step = 0; step < 5; step++)
        {
            _world.Step();
        }

        target.CurrentHp.Should().Be(100, "the skill is aborted at its landing, as the reference's magic finalizer aborts it");
        caster.IsCastingNow.Should().BeFalse();
    }

    [Fact]
    public void A_damage_breaks_a_magic_cast_while_it_can_still_be_interrupted()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var target = _world.Monster(0, 0);
        // A static skill keeps its hit time as it is, so the cast is still under way after one tick.
        var magic = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Buff")], ("isMagic", "2"), ("operateType", "A1"), ("targetType", "SELF"), ("hitTime", "1000"));
        SkillCastFlow.Start(caster, magic, target).Started.Should().BeTrue();
        _world.Step();

        caster.BreakCast();

        caster.IsCastingNow.Should().BeFalse();
    }

    [Fact]
    public void A_damage_does_not_break_a_physical_cast()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var physical = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Buff")], ("isMagic", "0"), ("operateType", "A1"), ("targetType", "SELF"), ("hitTime", "1000"));
        SkillCastFlow.Start(caster, physical, caster).Started.Should().BeTrue();
        _world.Step();

        caster.BreakCast();

        caster.IsCastingNow.Should().BeTrue("only a magic or a static skill can be broken");
    }

    [Fact]
    public void A_cast_is_not_broken_once_its_interrupt_tick_has_passed()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var magic = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Buff")], ("isMagic", "2"), ("operateType", "A1"), ("targetType", "SELF"), ("hitTime", "1000"));
        SkillCastFlow.Start(caster, magic, caster).Started.Should().BeTrue();

        // The cast lands on the tenth tick and can be broken until the eighth: after the eighth it is protected.
        for (var step = 0; step < 8; step++)
        {
            _world.Step();
        }

        caster.CanAbortCast.Should().BeFalse();
        caster.BreakCast();
        caster.IsCastingNow.Should().BeTrue();
    }

    [Fact]
    public void A_magic_skill_spends_a_charged_spiritshot_when_it_lands()
    {
        var caster = _world.Player("Caster");
        caster.ChargeShot(ShotType.SpiritShot);
        var magic = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Buff")], ("isMagic", "1"), ("operateType", "A1"), ("targetType", "SELF"), ("hitTime", "500"));
        SkillCastFlow.Start(caster, magic, caster).Started.Should().BeTrue();

        for (var step = 0; step < 20 && caster.IsCastingNow; step++)
        {
            _world.Step();
        }

        caster.IsCastingNow.Should().BeFalse();
        caster.IsChargedShot(ShotType.SpiritShot).Should().BeFalse("the magic skill uses the spiritshot when it lands");
    }

    [Fact]
    public void A_self_effect_reaches_the_caster_when_the_skill_lands()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var effects = new Dictionary<EffectScope, IReadOnlyList<EffectTemplate>> { [EffectScope.Self] = [HandlerFixtures.Effect("Buff")] };
        var skill = HandlerFixtures.Skill(1, effects, ("operateType", "A2"), ("targetType", "SELF"), ("isMagic", "2"), ("hitTime", "500"));
        SkillCastFlow.Start(caster, skill, caster).Started.Should().BeTrue();
        for (var step = 0; step < 5; step++)
        {
            _world.Step();
        }

        // The reference also adds an empty buff for the caster as the skill's target, so the test looks for the buff that holds the effect.
        caster.Effects.Effects.Should().ContainSingle(buff => buff.Skill.Id == skill.Id && buff.Effects.Count == 1);
    }

    [Fact]
    public void A_suicide_skill_kills_its_caster_when_it_lands()
    {
        var caster = _world.Player("Caster");
        caster.CurrentMp = 100;
        var suicide = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("Buff")], ("isMagic", "2"), ("operateType", "A1"), ("targetType", "SELF"), ("hitTime", "500"), ("isSuicideAttack", "true"));
        SkillCastFlow.Start(caster, suicide, caster).Started.Should().BeTrue();
        for (var step = 0; step < 5; step++)
        {
            _world.Step();
        }

        caster.IsDead.Should().BeTrue();
    }
}
