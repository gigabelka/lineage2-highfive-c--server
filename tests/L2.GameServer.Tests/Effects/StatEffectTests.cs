using FluentAssertions;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The effects that change a statistic while they last: the maximum HP and CP, by a difference or by a percentage, with a heal of the change, and the attack
/// trait. Each one is applied the way a skill applies it, and the statistic is read back while the buff lasts and after it ends.
/// </summary>
public sealed class StatEffectTests
{
    private readonly TargetWorld _world = new();

    /// <summary>A continuous skill with the given effects, which lasts five seconds.</summary>
    private static Skill Continuous(IReadOnlyList<EffectTemplate> effects, params (string Name, string Value)[] values) =>
        HandlerFixtures.WithGeneral(1, effects, values.Append(("operateType", "A2")).Append(("targetType", "ONE")).ToArray());

    [Fact]
    public void A_maximum_HP_difference_raises_the_maximum_while_the_buff_lasts()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var before = target.MaxHp;
        var skill = Continuous([HandlerFixtures.Effect("MaxHp", 0, ("power", "100"))]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);
        target.MaxHp.Should().Be(before + 100);

        target.Effects.StopSkillEffects(SkillFinishType.Removed, skill);
        target.MaxHp.Should().Be(before);
    }

    [Fact]
    public void A_maximum_HP_percentage_with_a_heal_raises_the_HP_by_the_change()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentHp = 100;
        var before = target.MaxHp;
        var skill = Continuous([HandlerFixtures.Effect("MaxHp", 0, ("type", "PER"), ("power", "50"), ("heal", "true"))]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        ((double)target.MaxHp).Should().BeApproximately(before * 1.5, 1, "the maximum is the percentage of the maximum");
        target.CurrentHp.Should().BeApproximately(100 + (before * 0.5), 1, "the heal is the change of the maximum");
    }

    [Fact]
    public void When_the_maximum_HP_falls_back_the_HP_is_brought_under_it()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var before = target.MaxHp;
        target.CurrentHp = before;
        var skill = Continuous([HandlerFixtures.Effect("MaxHp", 0, ("power", "100"), ("heal", "true"))]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);
        target.CurrentHp.Should().BeApproximately(before + 100, 0.0001, "the heal raised the HP with the maximum");

        target.Effects.StopSkillEffects(SkillFinishType.Removed, skill);

        target.CurrentHp.Should().Be(before, "the HP cannot stay above the maximum it has again");
    }

    [Fact]
    public void A_maximum_CP_difference_raises_the_CP_maximum_of_a_character_while_the_buff_lasts()
    {
        var caster = _world.Player("Caster");
        var target = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), "Hurt");
        var before = target.MaxCp;
        var skill = Continuous([HandlerFixtures.Effect("MaxCp", 0, ("power", "100"))]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);
        target.MaxCp.Should().Be(before + 100);

        target.Effects.StopSkillEffects(SkillFinishType.Removed, skill);
        target.MaxCp.Should().Be(before);
    }

    [Fact]
    public void An_attack_trait_scales_the_attack_as_the_trait_while_the_buff_lasts()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = Continuous([HandlerFixtures.Effect("AttackTrait", 0, ("SWORD", "50"))]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.Stats.AttackTrait(TraitType.Sword).Should().BeApproximately(1.5f, 0.0001f);
        target.Stats.HasAttackTrait(TraitType.Sword).Should().BeTrue();

        target.Effects.StopSkillEffects(SkillFinishType.Removed, skill);

        target.Stats.AttackTrait(TraitType.Sword).Should().Be(1f);
        target.Stats.HasAttackTrait(TraitType.Sword).Should().BeFalse();
    }

    [Fact]
    public void A_maximum_with_a_type_the_reference_does_not_have_is_refused()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = Continuous([HandlerFixtures.Effect("MaxHp", 0, ("type", "SOMETHING"), ("power", "10"))]);

        var act = () => skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        act.Should().Throw<InvalidDataException>().WithMessage("*SOMETHING*");
    }
}
