using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The effect list of a creature, as the reference's EffectList runs it: the stacking by abnormal type, the limits of the buff kinds, the herbs, the
/// timers of the abnormal time and of the effect ticks, the death, and the flags. The world's tick is the only clock, so each test steps it.
/// </summary>
public sealed class EffectListTests
{
    private readonly EffectRecorder _recorder = new();

    private static (WorldFixture World, TestMonster Target, Player Caster) Setup(SkillSettings? settings = null)
    {
        var world = WorldFixture.Create(skills: settings);
        var target = new TestMonster(world.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        var caster = PlayerFixtures.Create(world.Registry, WorldFixture.NextObjectId(), "Caster");
        return (world, target, caster);
    }

    /// <summary>A skill whose general effects are the given effects, or one plain buff when none is given.</summary>
    private Skill Make(int id, IReadOnlyDictionary<string, string>? values = null, params EffectTemplate[] effects)
    {
        var general = effects.Length > 0 ? effects : new[] { SkillFixtures.Effect("Buff") };
        return SkillFixtures.Make(SkillFixtures.Level(id, 1, values, SkillFixtures.Scoped(EffectScope.General, general)), new RecordingEffects(_recorder));
    }

    /// <summary>A passive skill whose passive effects are one plain buff.</summary>
    private Skill PassiveSkill(int id, IReadOnlyDictionary<string, string>? values = null, params EffectTemplate[] effects)
    {
        var passive = effects.Length > 0 ? effects : new[] { SkillFixtures.Effect("Buff") };
        return SkillFixtures.Make(
            SkillFixtures.Level(id, 1, values ?? SkillFixtures.Values(("operateType", "P")), SkillFixtures.Scoped(EffectScope.Passive, passive)),
            new RecordingEffects(_recorder));
    }

    /// <summary>The buff of a skill on a creature, as the skill's general effects make it.</summary>
    private static BuffInfo BuffOf(Skill skill, Creature caster, Creature target) => SkillFixtures.Buff(skill, caster, target);

    [Fact]
    public void A_continuous_buff_lands_starts_its_effects_and_is_on_the_list()
    {
        var (_, target, caster) = Setup();
        var skill = Make(1001);

        target.Effects.Add(BuffOf(skill, caster, target));

        target.Effects.Effects.Should().ContainSingle().Which.Skill.Should().BeSameAs(skill);
        target.Effects.BuffCount.Should().Be(1);
        _recorder.Calls.Should().Equal("start Buff 1001");
    }

    [Fact]
    public void A_buff_adds_its_stat_functions_while_it_lasts_and_takes_them_back_when_it_ends()
    {
        var (_, target, caster) = Setup();
        var effect = SkillFixtures.Effect("Buff", 0, SkillFixtures.Func("add", "pAtk", 100));
        var skill = Make(1001, null, effect);
        var before = target.CalcStat(Stat.PowerAttack, 10, null, null);

        var buff = BuffOf(skill, caster, target);
        target.Effects.Add(buff);
        var during = target.CalcStat(Stat.PowerAttack, 10, null, null);
        target.Effects.Remove(SkillFinishType.Removed, buff);
        var after = target.CalcStat(Stat.PowerAttack, 10, null, null);

        during.Should().Be(before + 100);
        after.Should().Be(before, "the functions are owned by the effect and the list takes them back by it");
        _recorder.Calls.Should().Equal("start Buff 1001", "exit Buff 1001");
    }

    [Fact]
    public void A_buff_ends_on_the_game_tick_its_abnormal_time_reaches_and_not_before()
    {
        var (world, target, caster) = Setup();
        var skill = Make(1001);
        var buff = BuffOf(skill, caster, target);
        buff.AbnormalTime = 3;
        target.Effects.Add(buff);

        for (var step = 0; step < 29; step++)
        {
            world.Step();
        }

        target.Effects.IsEmpty.Should().BeFalse("3 seconds are 30 ticks, and 29 ticks have passed");

        world.Step();

        target.Effects.IsEmpty.Should().BeTrue("the 30th tick is the end of the third second");
        buff.FinishType.Should().Be(SkillFinishType.Normal, "a buff that runs out ends normally, so its end effects can run");
        _recorder.Calls.Should().Contain("exit Buff 1001");
    }

    [Fact]
    public void An_effect_with_ticks_is_called_once_for_each_period_of_ticks_times_the_ratio_until_the_buff_ends()
    {
        var (world, target, caster) = Setup();
        var skill = Make(1001, null, SkillFixtures.Effect("Buff", ticks: 2));
        var buff = BuffOf(skill, caster, target);
        buff.AbnormalTime = 3;
        target.Effects.Add(buff);

        for (var step = 0; step < 30; step++)
        {
            world.Step();
        }

        // Two ticks of 666 ms each make 1332 ms: the first is due on the 14th game tick, the second at 2664 ms (the 27th), and the
        // third at 3996 ms would come after the buff's 30th tick.
        _recorder.Calls.Where(call => call.StartsWith("tick", StringComparison.Ordinal)).Should().HaveCount(2);
    }

    [Fact]
    public void A_toggle_whose_tick_does_not_continue_is_removed_with_a_removed_finish()
    {
        var (world, target, caster) = Setup();
        var skill = Make(1001, SkillFixtures.Values(("operateType", "T")), SkillFixtures.Effect("Buff", ticks: 1));
        target.Effects.Add(BuffOf(skill, caster, target));
        _recorder.ContinueForever = false;

        for (var step = 0; step < 7; step++)
        {
            world.Step();
        }

        target.Effects.IsEmpty.Should().BeTrue("the first tick at 666 ms stops the toggle");
        _recorder.Calls.Should().Contain("exit Buff 1001");
    }

    [Fact]
    public void A_toggle_whose_tick_continues_stays_on_the_list()
    {
        var (world, target, caster) = Setup();
        var skill = Make(1001, SkillFixtures.Values(("operateType", "T")), SkillFixtures.Effect("Buff", ticks: 1));
        target.Effects.Add(BuffOf(skill, caster, target));
        _recorder.ContinueForever = true;

        for (var step = 0; step < 30; step++)
        {
            world.Step();
        }

        target.Effects.Effects.Should().ContainSingle("a toggle whose tick says to go on keeps its place");
    }

    [Fact]
    public void A_weaker_effect_of_a_held_abnormal_type_is_refused_without_a_trace()
    {
        var (_, target, caster) = Setup();
        var strong = Make(1001, SkillFixtures.Values(("abnormalType", "ATTACK_SPEED_UP_BOW"), ("abnormalLevel", "2")));
        var weak = Make(1002, SkillFixtures.Values(("abnormalType", "ATTACK_SPEED_UP_BOW"), ("abnormalLevel", "1")));
        target.Effects.Add(BuffOf(strong, caster, target));

        target.Effects.Add(BuffOf(weak, caster, target));

        target.Effects.Effects.Should().ContainSingle().Which.Skill.Should().BeSameAs(strong);
        _recorder.Calls.Should().ContainSingle("the weaker one never starts").Which.Should().Be("start Buff 1001");
    }

    [Fact]
    public void An_effect_of_an_equal_or_higher_level_replaces_the_held_one()
    {
        var (_, target, caster) = Setup();
        var first = Make(1001, SkillFixtures.Values(("abnormalType", "ATTACK_SPEED_UP_BOW"), ("abnormalLevel", "2")));
        var equal = Make(1002, SkillFixtures.Values(("abnormalType", "ATTACK_SPEED_UP_BOW"), ("abnormalLevel", "2")));
        var higher = Make(1003, SkillFixtures.Values(("abnormalType", "ATTACK_SPEED_UP_BOW"), ("abnormalLevel", "3")));
        target.Effects.Add(BuffOf(first, caster, target));

        target.Effects.Add(BuffOf(equal, caster, target));
        target.Effects.Add(BuffOf(higher, caster, target));

        target.Effects.Effects.Should().ContainSingle().Which.Skill.Should().BeSameAs(higher);
        _recorder.Calls.Should().Equal("start Buff 1001", "exit Buff 1001", "start Buff 1002", "exit Buff 1002", "start Buff 1003");
    }

    [Fact]
    public void Buffs_without_an_abnormal_type_replace_only_the_same_skill()
    {
        var (_, target, caster) = Setup();
        var same = Make(1001);
        var sameAgain = Make(1001);
        var other = Make(1002);
        target.Effects.Add(BuffOf(same, caster, target));

        target.Effects.Add(BuffOf(sameAgain, caster, target));
        target.Effects.Add(BuffOf(other, caster, target));

        target.Effects.Effects.Select(info => info.Skill).Should().Equal(new[] { sameAgain, other }, "the first one of skill 1001 was replaced, the other skill kept its place");
    }

    [Fact]
    public void A_blocked_abnormal_type_refuses_the_effect_until_it_is_unblocked()
    {
        var (_, target, caster) = Setup();
        var skill = Make(1001, SkillFixtures.Values(("abnormalType", "ATTACK_SPEED_UP_BOW"), ("abnormalLevel", "1")));
        target.Effects.BlockAbnormalType(AbnormalType.AttackSpeedUpBow);

        target.Effects.Add(BuffOf(skill, caster, target));
        target.Effects.IsEmpty.Should().BeTrue();

        target.Effects.UnblockAbnormalType(AbnormalType.AttackSpeedUpBow);
        target.Effects.Add(BuffOf(skill, caster, target));
        target.Effects.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public void A_herb_is_set_aside_behind_a_buff_of_its_type_and_the_buff_comes_back_when_the_herb_ends()
    {
        var (_, target, caster) = Setup();
        var buff = Make(1001, SkillFixtures.Values(("abnormalType", "HP_RECOVER"), ("abnormalLevel", "1")));
        var herb = Make(1002, SkillFixtures.Values(("abnormalType", "HP_RECOVER"), ("abnormalLevel", "1"), ("abnormalInstant", "true")));
        var held = BuffOf(buff, caster, target);
        target.Effects.Add(held);

        var herbInfo = BuffOf(herb, caster, target);
        target.Effects.Add(herbInfo);

        held.IsInUse.Should().BeFalse("the herb takes the type, and the buff waits behind it");
        target.Effects.HiddenBuffsCount.Should().Be(1);
        target.Effects.BuffCount.Should().Be(1, "the set-aside buff does not count");
        target.Effects.FindByAbnormalType(AbnormalType.HpRecover).Should().BeSameAs(herbInfo);

        target.Effects.Remove(SkillFinishType.Removed, herbInfo);

        held.IsInUse.Should().BeTrue("the herb ended, so the buff comes back into use");
        target.Effects.HiddenBuffsCount.Should().Be(0);
        target.Effects.FindByAbnormalType(AbnormalType.HpRecover).Should().BeSameAs(held);
    }

    [Fact]
    public void The_oldest_buff_goes_when_a_new_one_would_pass_the_buff_limit()
    {
        var settings = TestSkills.Default with { MaxBuffAmount = 2 };
        var (_, target, caster) = Setup(settings);
        var first = Make(1001);
        var second = Make(1002);
        var third = Make(1003);
        target.Effects.Add(BuffOf(first, caster, target));
        target.Effects.Add(BuffOf(second, caster, target));

        target.Effects.Add(BuffOf(third, caster, target));

        target.Effects.Effects.Select(info => info.Skill).Should().Equal(new[] { second, third }, "the oldest buff made room");
        _recorder.Calls.Should().Contain("exit Buff 1001");
    }

    [Fact]
    public void Debuffs_do_not_take_a_buff_slot()
    {
        var settings = TestSkills.Default with { MaxBuffAmount = 1 };
        var (_, target, caster) = Setup(settings);
        var debuff1 = Make(1001, SkillFixtures.Values(("isDebuff", "true")));
        var debuff2 = Make(1002, SkillFixtures.Values(("isDebuff", "true")));

        target.Effects.Add(BuffOf(debuff1, caster, target));
        target.Effects.Add(BuffOf(debuff2, caster, target));

        target.Effects.Effects.Should().HaveCount(2);
        target.Effects.StopAllDebuffs();
        target.Effects.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void Dances_have_their_own_limit_and_do_not_use_the_buff_slots()
    {
        var settings = TestSkills.Default with { MaxDanceAmount = 1 };
        var (_, target, caster) = Setup(settings);
        var dance1 = Make(1001, SkillFixtures.Values(("isMagic", "3")));
        var dance2 = Make(1002, SkillFixtures.Values(("isMagic", "3")));
        var buff = Make(1003);

        target.Effects.Add(BuffOf(dance1, caster, target));
        target.Effects.Add(BuffOf(dance2, caster, target));
        target.Effects.Add(BuffOf(buff, caster, target));

        target.Effects.DanceCount.Should().Be(1);
        target.Effects.BuffCount.Should().Be(1, "the buff is not a dance");
    }

    [Fact]
    public void Triggered_buffs_have_their_own_limit()
    {
        var settings = TestSkills.Default with { MaxTriggeredBuffAmount = 1 };
        var (_, target, caster) = Setup(settings);
        var first = Make(1001, SkillFixtures.Values(("isTriggeredSkill", "true")));
        var second = Make(1002, SkillFixtures.Values(("isTriggeredSkill", "true")));

        target.Effects.Add(BuffOf(first, caster, target));
        target.Effects.Add(BuffOf(second, caster, target));

        target.Effects.TriggeredBuffCount.Should().Be(1);
        target.Effects.FindBySkillId(1002).Should().NotBeNull();
    }

    [Fact]
    public void Toggles_are_not_limited()
    {
        var settings = TestSkills.Default with { MaxBuffAmount = 1 };
        var (_, target, caster) = Setup(settings);
        for (var id = 1001; id < 1004; id++)
        {
            target.Effects.Add(BuffOf(Make(id, SkillFixtures.Values(("operateType", "T"))), caster, target));
        }

        target.Effects.Effects.Should().HaveCount(3);
    }

    [Fact]
    public void Each_level_of_divine_inspiration_adds_a_buff_slot()
    {
        var (_, target, _) = Setup();
        var before = target.MaxBuffCount;

        target.AddSkill(SkillFixtures.Make(SkillFixtures.Level(1405, 2)));

        before.Should().Be(20, "the datapack's default buff limit");
        target.MaxBuffCount.Should().Be(22, "the level of Divine Inspiration adds to the limit");
    }

    [Fact]
    public void A_passive_replaces_the_passive_of_its_skill_and_is_kept_apart_from_the_buffs()
    {
        var (_, _, caster) = Setup();
        var passive = PassiveSkill(1405);
        var again = PassiveSkill(1405);

        caster.Effects.Add(PassiveOf(passive, caster));
        caster.Effects.Add(PassiveOf(again, caster));

        caster.Effects.Passives.Should().ContainSingle().Which.Skill.Should().BeSameAs(again);
        caster.Effects.Effects.Should().BeEmpty();
    }

    [Fact]
    public void A_dead_creature_takes_no_buff_but_takes_a_passive()
    {
        var (_, target, caster) = Setup();
        target.Die();
        var skill = Make(1001);
        var passive = PassiveSkill(1405);

        target.Effects.Add(BuffOf(skill, caster, target));
        target.Effects.Add(PassiveOf(passive, target));

        target.Effects.Effects.Should().BeEmpty("a dead creature gets no buff");
        target.Effects.Passives.Should().HaveCount(1, "a passive is given to the dead as well");
    }

    [Fact]
    public void Dying_ends_the_effects_that_do_not_stay_through_a_death_and_keeps_the_others()
    {
        var (_, target, caster) = Setup();
        var ends = Make(1001, SkillFixtures.Values(("stayAfterDeath", "false")));
        var stays = Make(1002, SkillFixtures.Values(("stayAfterDeath", "true")));
        target.Effects.Add(BuffOf(ends, caster, target));
        target.Effects.Add(BuffOf(stays, caster, target));

        target.Die();

        target.Effects.Effects.Select(info => info.Skill).Should().Equal(stays);
        _recorder.Calls.Should().Contain("exit Buff 1001");
    }

    [Fact]
    public void A_root_effect_sets_the_rooted_flag_while_it_is_on_the_list()
    {
        var (_, target, caster) = Setup();
        var skill = Make(1001, null, SkillFixtures.Effect("Root"));
        var buff = BuffOf(skill, caster, target);

        target.Effects.Add(buff);
        target.Effects.IsAffected(EffectFlagKind.Rooted).Should().BeTrue();

        target.Effects.Remove(SkillFinishType.Removed, buff);
        target.Effects.IsAffected(EffectFlagKind.Rooted).Should().BeFalse();
    }

    [Fact]
    public void An_invincibility_effect_makes_the_creature_invulnerable()
    {
        var (_, target, caster) = Setup();
        var skill = Make(1001, null, SkillFixtures.Effect("Invincible"));
        var buff = BuffOf(skill, caster, target);

        target.Effects.Add(buff);
        target.IsInvul.Should().BeTrue();

        target.Effects.Remove(SkillFinishType.Removed, buff);
        target.IsInvul.Should().BeFalse();
    }

    [Fact]
    public void A_passive_is_not_in_the_flag_mask_of_the_creature()
    {
        var (_, target, _) = Setup();
        var passive = PassiveSkill(1405, null, SkillFixtures.Effect("Root"));

        target.Effects.Add(PassiveOf(passive, target));

        target.Effects.IsAffected(EffectFlagKind.Rooted).Should().BeFalse("the reference's flags are the buffs', the triggered, the dances, the toggles and the debuffs");
    }

    [Fact]
    public void The_list_is_run_by_the_task_only_while_it_holds_a_timed_buff()
    {
        var (world, target, caster) = Setup();
        target.Effects.Add(BuffOf(Make(1001), caster, target));
        world.Registry.Effects.ListCount.Should().Be(0, "an untimed buff does not ask for the task");

        var timed = BuffOf(Make(1002), caster, target);
        timed.AbnormalTime = 2;
        target.Effects.Add(timed);
        world.Step();
        world.Registry.Effects.ListCount.Should().Be(1, "a timed buff asks for the task, which takes the request on the next tick");

        for (var step = 0; step < 20; step++)
        {
            world.Step();
        }

        world.Registry.Effects.ListCount.Should().Be(0, "the timed buff ended, and the list has no timer left");
    }

    [Fact]
    public void Stopping_a_buff_by_its_abnormal_type_reports_whether_one_was_held()
    {
        var (_, target, caster) = Setup();
        var skill = Make(1001, SkillFixtures.Values(("abnormalType", "ATTACK_SPEED_UP_BOW"), ("abnormalLevel", "1")));
        target.Effects.Add(BuffOf(skill, caster, target));

        target.Effects.StopSkillEffects(SkillFinishType.Removed, AbnormalType.AttackSpeedUpBow).Should().BeTrue();
        target.Effects.StopSkillEffects(SkillFinishType.Removed, AbnormalType.AttackSpeedUpBow).Should().BeFalse();
    }

    private static BuffInfo PassiveOf(Skill skill, Creature creature)
    {
        var info = new BuffInfo(creature, creature, skill);
        skill.ApplyEffectScope(EffectScope.Passive, info, applyInstantEffects: false, addContinuousEffects: true);
        return info;
    }
}
