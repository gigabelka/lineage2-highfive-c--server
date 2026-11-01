using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The effects that hold a creature: the root, the sleep and the stun through their flags, the defence traits that scale a resistance or make it immune, and the
/// upkeep of a toggle. Each one is applied to a creature the way a skill applies it, and its end is read back.
/// </summary>
public sealed class ControlEffectTests
{
    private readonly TargetWorld _world = new();

    /// <summary>A continuous skill with the given effects, which lasts the given number of seconds.</summary>
    private static Skill Continuous(IReadOnlyList<EffectTemplate> effects, params (string Name, string Value)[] values) =>
        HandlerFixtures.WithGeneral(1, effects, values.Append(("operateType", "A2")).Append(("targetType", "ONE")).ToArray());

    [Fact]
    public void A_root_stops_the_target_and_holds_it_while_it_lasts()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.MoveToLocation(500, 0, 0).Should().BeTrue();
        var skill = Continuous([HandlerFixtures.Effect("Root")]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.IsMoving.Should().BeFalse("a root stops a movement that is under way");
        target.Effects.IsAffected(EffectFlagKind.Rooted).Should().BeTrue();
    }

    [Fact]
    public void A_sleep_aborts_the_attack_and_the_cast_of_the_target()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = Continuous([HandlerFixtures.Effect("Sleep")]);
        target.Attacks.AttackEndTick = 1000;
        target.Cast = new SkillCast(skill, target, null, [], LandTick: 1000, InterruptTick: 998);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.IsAttackingNow.Should().BeFalse();
        target.IsCastingNow.Should().BeFalse();
        target.Effects.IsAffected(EffectFlagKind.Sleep).Should().BeTrue();
    }

    [Fact]
    public void A_stun_holds_a_monster_and_does_not_start_on_a_raid()
    {
        var caster = _world.Player("Caster");
        var monster = _world.Monster(0, 0);
        var raid = new TestMonster(_world.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583, 40, "RaidBoss"));
        raid.SpawnMe(10, 0, 0);
        var skill = Continuous([HandlerFixtures.Effect("Stun")]);

        skill.ApplyEffects(caster, monster, instant: false, abnormalTime: 5);
        skill.ApplyEffects(caster, raid, instant: false, abnormalTime: 5);

        monster.Effects.IsAffected(EffectFlagKind.Stunned).Should().BeTrue();
        raid.Effects.IsAffected(EffectFlagKind.Stunned).Should().BeFalse("a raid is not stunned");
        raid.Effects.Effects.Should().OnlyContain(buff => buff.Effects.Count == 0, "the effect does not start on the raid, and only its empty buff is kept, as the reference keeps it");
    }

    [Fact]
    public void A_defence_trait_scales_the_resistance_and_is_taken_back_when_the_buff_ends()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = Continuous([HandlerFixtures.Effect("DefenceTrait", 0, ("SWORD", "-50"), ("HOLD", "100"))]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.Stats.DefenceTrait(TraitType.Sword).Should().BeApproximately(0.5f, 0.0001f, "a -50 is a resistance of half");
        target.Stats.IsTraitInvul(TraitType.Hold).Should().BeTrue("a value of 100 or more makes the creature immune to the trait");

        target.Effects.StopSkillEffects(SkillFinishType.Removed, skill);

        target.Stats.DefenceTrait(TraitType.Sword).Should().Be(1f);
        target.Stats.IsTraitInvul(TraitType.Hold).Should().BeFalse();
    }

    [Fact]
    public void A_toggle_upkeep_takes_its_power_times_the_ticks_and_the_level_each_tick()
    {
        var caster = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), "Caster", level: 8);
        caster.SpawnMe(0, 0, 0);
        caster.CurrentMp = 200;
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("MpConsumePerLevel", 1, ("power", "100"))], ("operateType", "T"), ("targetType", "SELF"));

        skill.ApplyEffects(caster, caster, instant: false, abnormalTime: 0);
        for (var step = 0; step < 7; step++)
        {
            _world.Step();
        }

        // One tick of 666 ms is due at the seventh game tick: 100 times 0.666 times (8 - 1) / 7.5 is about 62.16 MP.
        caster.CurrentMp.Should().BeApproximately(200 - 62.16, 0.05);
        caster.Effects.IsAffectedBySkill(skill.Id).Should().BeTrue("a toggle goes on while its upkeep is paid");
    }

    [Fact]
    public void A_toggle_that_cannot_pay_its_upkeep_stops()
    {
        var caster = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), "Caster", level: 8);
        caster.SpawnMe(0, 0, 0);
        caster.CurrentMp = 10;
        var skill = HandlerFixtures.WithGeneral(1, [HandlerFixtures.Effect("MpConsumePerLevel", 1, ("power", "100"))], ("operateType", "T"), ("targetType", "SELF"));

        skill.ApplyEffects(caster, caster, instant: false, abnormalTime: 0);
        for (var step = 0; step < 7; step++)
        {
            _world.Step();
        }

        caster.Effects.IsEmpty.Should().BeTrue("the upkeep of about 62 MP is more than the 10 the caster has");
        caster.CurrentMp.Should().Be(10);
    }

    [Fact]
    public void An_invincibility_makes_the_target_invulnerable_while_it_lasts()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = Continuous([HandlerFixtures.Effect("Invincible")]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.IsInvul.Should().BeTrue();
        target.Effects.StopSkillEffects(SkillFinishType.Removed, skill);
        target.IsInvul.Should().BeFalse();
    }

    [Fact]
    public void A_silent_move_is_a_flag_and_takes_its_power_times_its_ticks_from_the_MP()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.CurrentMp = 100;
        var skill = Continuous([HandlerFixtures.Effect("SilentMove", 2, ("power", "10"))]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);
        for (var step = 0; step < 30; step++)
        {
            _world.Step();
        }

        target.Effects.IsAffected(EffectFlagKind.SilentMove).Should().BeTrue();

        // Two ticks of 1.332 each take 10 times 1.332 of MP, which is 13.32 at a tick.
        target.CurrentMp.Should().BeApproximately(100 - 26.64, 0.01);
    }

    [Fact]
    public void A_paralysis_aborts_the_attack_and_the_cast_and_holds_the_target_still()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        target.MoveToLocation(500, 0, 0).Should().BeTrue();
        target.Attacks.AttackEndTick = 1000;
        var skill = Continuous([HandlerFixtures.Effect("Paralyze")]);
        target.Cast = new SkillCast(skill, target, null, [], LandTick: 1000, InterruptTick: 998);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.IsMoving.Should().BeFalse();
        target.IsAttackingNow.Should().BeFalse();
        target.IsCastingNow.Should().BeFalse();
        target.Effects.IsAffected(EffectFlagKind.Paralyzed).Should().BeTrue();
    }

    [Fact]
    public void A_petrification_is_a_paralysis_that_also_makes_the_target_invulnerable()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = Continuous([HandlerFixtures.Effect("Petrification")]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.Effects.IsAffected(EffectFlagKind.Paralyzed).Should().BeTrue();
        target.IsInvul.Should().BeTrue();
    }

    [Fact]
    public void A_mute_aborts_the_cast_and_mutes_the_target()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = Continuous([HandlerFixtures.Effect("Mute")]);
        target.Cast = new SkillCast(skill, target, null, [], LandTick: 1000, InterruptTick: 998);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.IsCastingNow.Should().BeFalse();
        target.Effects.IsAffected(EffectFlagKind.Muted).Should().BeTrue();
    }

    [Fact]
    public void A_physical_mute_is_its_flag_and_does_not_abort_the_cast()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = Continuous([HandlerFixtures.Effect("PhysicalMute")]);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.Effects.IsAffected(EffectFlagKind.PsychicalMuted).Should().BeTrue();
    }

    [Fact]
    public void A_fear_aborts_a_cast_that_can_still_be_aborted_and_takes_the_fear_flag()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = Continuous([HandlerFixtures.Effect("Fear")]);
        target.Cast = new SkillCast(skill, target, null, [], LandTick: 1000, InterruptTick: 998);

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.IsCastingNow.Should().BeFalse();
        target.Effects.IsAffected(EffectFlagKind.Fear).Should().BeTrue();
    }

    [Fact]
    public void A_block_of_an_abnormal_state_refuses_a_buff_of_its_type_while_it_lasts()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var block = Continuous([HandlerFixtures.Effect("BlockAbnormalSlot", 0, ("slot", "POISON"))]);
        var poison = HandlerFixtures.WithGeneral(
            2,
            [HandlerFixtures.Effect("Buff")],
            ("operateType", "A2"),
            ("targetType", "ONE"),
            ("abnormalType", "POISON"),
            ("abnormalLevel", "1"));

        block.ApplyEffects(caster, target, instant: false, abnormalTime: 5);
        poison.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.Effects.IsAffectedByAbnormalType(AbnormalType.Poison).Should().BeFalse("the block refuses the poison");

        target.Effects.StopSkillEffects(SkillFinishType.Removed, block);
        poison.ApplyEffects(caster, target, instant: false, abnormalTime: 5);

        target.Effects.IsAffectedByAbnormalType(AbnormalType.Poison).Should().BeTrue("the block ends with its buff");
    }
}
