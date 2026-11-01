using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The cancel of a slot of buffs or debuffs, and the three effects that hold a state while they last: the cloak slot of a character, the immobilised
/// state, and the movement that the state refuses. The chances are set to one hundred, so a cancel's roll always passes.
/// </summary>
public sealed class CancelAndStateEffectTests
{
    private readonly TargetWorld _world = new();

    /// <summary>A continuous buff with the given id, which a cancel of the buff slot can take off.</summary>
    private static Skill Buff(int id) =>
        HandlerFixtures.WithGeneral(id, [HandlerFixtures.Effect("Buff")], ("operateType", "A2"), ("targetType", "ONE"));

    /// <summary>A continuous debuff with the given id, which a cancel of the debuff slot can take off.</summary>
    private static Skill Debuff(int id) =>
        HandlerFixtures.WithGeneral(id, [HandlerFixtures.Effect("Buff")], ("operateType", "A2"), ("targetType", "ONE"), ("isDebuff", "true"));

    /// <summary>An instant cancel of the given slot, at the rate and the maximum, with both chances of the skill set to one hundred.</summary>
    private static Skill Cancel(string slot, int rate, int max) =>
        HandlerFixtures.WithGeneral(
            3,
            [HandlerFixtures.Effect("DispelByCategory", 0, ("slot", slot), ("rate", rate.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("max", max.ToString(System.Globalization.CultureInfo.InvariantCulture)))],
            ("operateType", "A1"),
            ("targetType", "ONE"),
            ("minChance", "100"),
            ("maxChance", "100"));

    /// <summary>A skill that holds its target in the given state: one effect, applied to the creature it is given to, as a continuous buff.</summary>
    private static Skill Holder(int id, string effect) =>
        HandlerFixtures.WithGeneral(id, [HandlerFixtures.Effect(effect)], ("operateType", "A2"), ("targetType", "SELF"));

    [Fact]
    public void A_debuff_cancel_takes_off_the_number_of_debuffs_it_names()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        Debuff(10).ApplyEffects(caster, target, instant: false, abnormalTime: 10);
        Debuff(11).ApplyEffects(caster, target, instant: false, abnormalTime: 10);

        Cancel("debuff", rate: 100, max: 1).ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.Debuffs.Should().HaveCount(1, "the maximum of the cancel is one debuff");
    }

    [Fact]
    public void A_buff_cancel_takes_off_a_buff_the_roll_of_which_passes()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        Buff(20).ApplyEffects(caster, target, instant: false, abnormalTime: 10);

        Cancel("buff", rate: 100, max: 5).ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.IsEmpty.Should().BeTrue("a rate of one hundred against a buff of magic level zero always passes");
    }

    [Fact]
    public void A_debuff_is_not_taken_by_the_buff_slot()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        Debuff(10).ApplyEffects(caster, target, instant: false, abnormalTime: 10);

        Cancel("buff", rate: 100, max: 5).ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.Debuffs.Should().HaveCount(1, "the buff slot reads the buffs, the triggered buffs and the dances, not the debuffs");
    }

    [Fact]
    public void A_cancel_of_an_unknown_slot_takes_nothing()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        Buff(20).ApplyEffects(caster, target, instant: false, abnormalTime: 10);
        Debuff(10).ApplyEffects(caster, target, instant: false, abnormalTime: 10);

        Cancel("other", rate: 100, max: 5).ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        target.Effects.Effects.Should().HaveCount(2);
    }

    [Fact]
    public void The_cloak_slot_of_a_character_is_enabled_while_the_effect_lasts()
    {
        var player = _world.Player("Player");
        var holder = Holder(30, "EnableCloak");

        holder.ApplyEffects(player, player, instant: false, abnormalTime: 10);
        player.CloakSlotEnabled.Should().BeTrue();

        player.Effects.StopSkillEffects(SkillFinishType.Removed, holder);
        player.CloakSlotEnabled.Should().BeFalse();
    }

    [Fact]
    public void The_cloak_slot_is_not_given_to_a_monster()
    {
        var player = _world.Player("Player");
        var monster = _world.Monster(0, 0);

        Holder(30, "EnableCloak").ApplyEffects(player, monster, instant: false, abnormalTime: 10);

        monster.Effects.Effects.SelectMany(info => info.Effects).Should().BeEmpty("the effect can start only on a character, so the buff holds no effect");
    }

    [Fact]
    public void An_immobile_buff_refuses_the_movement_of_its_creature_until_it_ends()
    {
        var caster = _world.Player("Caster");
        var monster = _world.Monster(0, 0);
        var holder = Holder(31, "ImmobileBuff");

        holder.ApplyEffects(caster, monster, instant: false, abnormalTime: 10);
        monster.IsImmobilized.Should().BeTrue();
        monster.MoveToLocation(500, 0, 0).Should().BeFalse("an immobilised creature cannot walk");

        monster.Effects.StopSkillEffects(SkillFinishType.Removed, holder);
        monster.IsImmobilized.Should().BeFalse();
        monster.MoveToLocation(500, 0, 0).Should().BeTrue("the immobilised state has ended");
    }

    [Fact]
    public void A_dead_creature_refuses_to_walk()
    {
        var monster = _world.Monster(0, 0);
        monster.Die();

        monster.MoveToLocation(500, 0, 0).Should().BeFalse("a creature that is dead does not walk");
    }
}
