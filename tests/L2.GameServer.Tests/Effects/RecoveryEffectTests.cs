using FluentAssertions;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The dispel of the buffs of an abnormal type, by the level the datapack names, and the resurrection of a character, which offers the dead character a
/// resurrection rather than raising it.
/// </summary>
public sealed class RecoveryEffectTests
{
    private readonly TargetWorld _world = new();

    /// <summary>A continuous skill of the poison type at the given level, which a dispel can take off.</summary>
    private static Skill Poison(int id, int abnormalLevel) =>
        HandlerFixtures.WithGeneral(
            id,
            [HandlerFixtures.Effect("Buff")],
            ("operateType", "A2"),
            ("targetType", "ONE"),
            ("abnormalType", "POISON"),
            ("abnormalLevel", abnormalLevel.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private static Skill Dispel(string dispel) =>
        HandlerFixtures.WithGeneral(2, [HandlerFixtures.Effect("DispelBySlot", 0, ("dispel", dispel))], ("operateType", "A1"), ("targetType", "ONE"));

    [Fact]
    public void A_dispel_takes_off_a_buff_of_its_type_whose_level_is_at_or_below_its_level()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var poison = Poison(1, abnormalLevel: 2);
        poison.ApplyEffects(caster, target, instant: false, abnormalTime: 10);
        target.Effects.BuffCount.Should().Be(1);

        Dispel("POISON,3").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.IsEmpty.Should().BeTrue("the dispel removes a poison of level 2 for its level 3");
    }

    [Fact]
    public void A_dispel_leaves_a_buff_whose_level_is_above_its_level()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        Poison(1, abnormalLevel: 4).ApplyEffects(caster, target, instant: false, abnormalTime: 10);

        Dispel("POISON,3").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.BuffCount.Should().Be(1, "a poison of level 4 is above the level 3 of the dispel");
    }

    [Fact]
    public void A_dispel_of_a_negative_level_takes_off_any_buff_of_its_type()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        Poison(1, abnormalLevel: 9).ApplyEffects(caster, target, instant: false, abnormalTime: 10);

        Dispel("POISON,-1").ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.IsEmpty.Should().BeTrue("a negative level removes the buff whatever its level");
    }

    [Fact]
    public void A_resurrection_by_a_character_offers_the_dead_character_a_resurrection_with_the_restore_of_the_skill()
    {
        var caster = _world.Player("Caster");
        var dead = _world.Player("Dead", x: 50);
        dead.Die();
        var skill = HandlerFixtures.WithGeneral(3, [HandlerFixtures.Effect("Resurrection", 0, ("power", "100"))], ("operateType", "A1"), ("targetType", "PC_BODY"));

        skill.ApplyEffects(caster, dead, instant: true, abnormalTime: 0);

        dead.PendingRevive.Should().NotBeNull();
        dead.PendingRevive!.Reviver.Should().BeSameAs(caster);
        dead.PendingRevive.RestorePercent.Should().Be(100, "a power of 100 is kept whole, as the reference's restore formula does");
        dead.IsDead.Should().BeTrue("the offer is made; the character is raised only when it answers");
    }

    [Fact]
    public void A_resurrection_is_not_offered_to_a_character_that_is_alive()
    {
        var caster = _world.Player("Caster");
        var alive = _world.Player("Alive", x: 50);
        var skill = HandlerFixtures.WithGeneral(3, [HandlerFixtures.Effect("Resurrection", 0, ("power", "100"))], ("operateType", "A1"), ("targetType", "PC_BODY"));

        skill.ApplyEffects(caster, alive, instant: true, abnormalTime: 0);

        alive.PendingRevive.Should().BeNull("a living character has nothing to be resurrected from");
    }

    [Fact]
    public void A_monster_cannot_resurrect_yet_because_its_decay_is_not_ported()
    {
        var monster = _world.Monster(0, 0);
        var target = _world.Player("Dead", x: 50);
        target.Die();
        var skill = HandlerFixtures.WithGeneral(3, [HandlerFixtures.Effect("Resurrection", 0, ("power", "100"))], ("operateType", "A1"), ("targetType", "PC_BODY"));

        var act = () => skill.ApplyEffects(monster, target, instant: true, abnormalTime: 0);

        act.Should().Throw<NotSupportedException>().WithMessage("*M7*");
    }

    [Fact]
    public void Dispel_all_removes_every_effect_of_the_target()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        Poison(1, abnormalLevel: 2).ApplyEffects(caster, target, instant: false, abnormalTime: 10);
        var dispelAll = HandlerFixtures.WithGeneral(2, [HandlerFixtures.Effect("DispelAll")], ("operateType", "A1"), ("targetType", "ONE"));

        dispelAll.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void Dispel_by_slot_probability_removes_the_buffs_of_its_types_when_its_rate_always_rolls()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        Poison(1, abnormalLevel: 2).ApplyEffects(caster, target, instant: false, abnormalTime: 10);
        var dispel = HandlerFixtures.WithGeneral(
            2,
            [HandlerFixtures.Effect("DispelBySlotProbability", 0, ("dispel", "POISON"), ("rate", "100"))],
            ("operateType", "A1"),
            ("targetType", "ONE"));

        dispel.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.IsAffectedByAbnormalType(AbnormalType.Poison).Should().BeFalse();
    }

    [Fact]
    public void Dispel_by_slot_probability_with_no_chance_removes_nothing()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        Poison(1, abnormalLevel: 2).ApplyEffects(caster, target, instant: false, abnormalTime: 10);
        var dispel = HandlerFixtures.WithGeneral(
            2,
            [HandlerFixtures.Effect("DispelBySlotProbability", 0, ("dispel", "POISON"), ("rate", "0"))],
            ("operateType", "A1"),
            ("targetType", "ONE"));

        dispel.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.BuffCount.Should().Be(1);
    }
}
