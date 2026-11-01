using System.Globalization;
using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Skills;

public sealed class SkillTests
{
    private static Dictionary<string, string> Values(params (string Name, string Value)[] pairs) => pairs.ToDictionary(pair => pair.Name, pair => pair.Value);

    /// <summary>The formula view of a skill, which the formulas read through the interface.</summary>
    private static IFormulaSkill AsFormula(IFormulaSkill formula) => formula;

    /// <summary>The effects of one scope, one recorded effect for each name.</summary>
    private static Dictionary<EffectScope, IReadOnlyList<EffectTemplate>> Effects(EffectScope scope, params string[] names) =>
        new Dictionary<EffectScope, IReadOnlyList<EffectTemplate>> { [scope] = names.Select(name => SkillFixtures.Effect(name)).ToList() };

    [Fact]
    public void A_level_reads_its_identity_and_fills_the_defaults_the_reference_fills()
    {
        var skill = SkillFixtures.Make(SkillFixtures.Level(1001, 2));

        skill.Id.Should().Be(1001);
        skill.Level.Should().Be(2);
        skill.DisplayId.Should().Be(1001, "the display id defaults to the skill's id");
        skill.DisplayLevel.Should().Be(2);
        skill.CastRange.Should().Be(-1);
        skill.EffectRange.Should().Be(-1);
        skill.Element.Should().Be(-1, "a skill with no element reads -1");
        skill.ActivateRate.Should().Be(-1);
        skill.MinChance.Should().Be(10);
        skill.MaxChance.Should().Be(90);
        skill.TargetType.Should().Be(TargetType.Self, "the reference's default target is the caster");
        skill.AbnormalType.Should().Be(AbnormalType.None);
        skill.BasicProperty.Should().BeNull("NONE is no attribute");
        skill.FlyType.Should().BeNull();
        skill.Icon.Should().Be("icon.skill0000");
        skill.CanBeDispelled.Should().BeTrue();
        skill.ChannelingTickInterval.Should().Be(2000, "the datapack gives seconds and the port keeps milliseconds");
        skill.ChannelingTickInitialDelay.Should().Be(2000);
    }

    [Fact]
    public void The_reuse_key_is_the_skill_id_times_1021_plus_the_level()
    {
        var skill = SkillFixtures.Make(SkillFixtures.Level(20, 3));

        skill.ReuseKey.Should().Be(20 * 1021 + 3);
        Skill.SkillKey(20, 3).Should().Be(20423);
    }

    [Fact]
    public void An_enchanted_level_is_its_route_and_its_step_and_a_base_level_is_neither()
    {
        var enchanted = SkillFixtures.Make(SkillFixtures.Level(20, 808));
        var baseLevel = SkillFixtures.Make(SkillFixtures.Level(20, 2));

        enchanted.EnchantRoute.Should().Be(8);
        enchanted.EnchantStep.Should().Be(7);
        baseLevel.EnchantRoute.Should().Be(0);
        baseLevel.EnchantStep.Should().Be(-1);
    }

    [Fact]
    public void An_operate_type_the_datapack_does_not_name_refuses_the_level()
    {
        var act = () => SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("operateType", "Z9"))));

        act.Should().Throw<InvalidDataException>().WithMessage("*Z9*");
    }

    [Fact]
    public void The_power_is_the_reference_float_so_1_3_is_not_the_double_1_3()
    {
        var skill = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("power", "1.3"))));

        skill.Power.Should().Be(1.2999999523162842, "the reference reads the power as a float");
        skill.PvpPower.Should().Be(skill.Power, "a pvp power that is not given is the power");
        skill.PvePower.Should().Be(skill.Power);
    }

    [Fact]
    public void The_power_for_a_player_and_for_a_monster_is_the_one_the_datapack_gives_for_each()
    {
        var skill = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("power", "100"), ("pvpPower", "60"), ("pvePower", "150"))));

        skill.GetPower(isPvP: true, isPvE: false).Should().Be(60);
        skill.GetPower(isPvP: false, isPvE: true).Should().Be(150);
        skill.GetPower(isPvP: false, isPvE: false).Should().Be(100);
    }

    [Theory]
    [InlineData(1, 30, 60)]   // below level 100 the override replaces the datapack's time
    [InlineData(105, 30, 90)] // from 100 to 139 the override is added to the datapack's time
    [InlineData(140, 30, 30)] // 140 is in neither range, so the datapack's time stands
    public void A_duration_override_replaces_or_adds_to_the_datapack_time_by_level(int level, int datapackTime, int expected)
    {
        var settings = TestSkills.Default with
        {
            DurationOverrides = new Dictionary<int, int> { [1001] = 60 },
        };
        var skill = SkillFixtures.Make(SkillFixtures.Level(1001, level, Values(("abnormalTime", datapackTime.ToString(CultureInfo.InvariantCulture)))), settings: settings);

        skill.AbnormalTime.Should().Be(expected);
    }

    [Fact]
    public void A_toggle_keeps_its_datapack_time_whatever_the_override_says()
    {
        var settings = TestSkills.Default with
        {
            DurationOverrides = new Dictionary<int, int> { [1001] = 60 },
        };
        var skill = SkillFixtures.Make(SkillFixtures.Level(1001, 1, Values(("operateType", "T"), ("abnormalTime", "30"))), settings: settings);

        skill.AbnormalTime.Should().Be(30);
    }

    [Theory]
    [InlineData("0", false, false, false)]
    [InlineData("1", true, false, false)]
    [InlineData("2", false, true, false)]
    [InlineData("3", false, false, true)]
    public void The_magic_flag_says_physical_magical_static_or_dance(string flag, bool magic, bool isStatic, bool dance)
    {
        var skill = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("isMagic", flag))));

        skill.IsMagic.Should().Be(magic);
        skill.IsStatic.Should().Be(isStatic);
        skill.IsDance.Should().Be(dance);
        skill.IsPhysical.Should().Be(flag == "0");
    }

    [Fact]
    public void An_instant_skill_is_not_continuous_and_a_self_continuous_one_is_only_self_continuous()
    {
        var instant = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("operateType", "A1"))));
        var selfContinuous = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("operateType", "A3"))));

        instant.IsContinuous.Should().BeFalse();
        selfContinuous.IsContinuous.Should().BeTrue("a self-continuous skill is continuous for its caster");
        selfContinuous.IsSelfContinuous.Should().BeTrue();
    }

    [Fact]
    public void A_skill_that_hits_is_damage_and_a_buff_is_not()
    {
        var damage = SkillFixtures.Make(SkillFixtures.Level(1, 1, effects: Effects(EffectScope.General, "Backstab")));
        var buff = SkillFixtures.Make(SkillFixtures.Level(2, 1, effects: Effects(EffectScope.General, "Buff")));

        damage.IsDamage.Should().BeTrue("Backstab is a physical attack");
        buff.IsDamage.Should().BeFalse();
    }

    [Fact]
    public void A_skill_with_a_negative_effect_point_harms_its_target_unless_it_targets_the_caster()
    {
        var harmful = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("effectPoint", "-10"), ("targetType", "ONE"))));
        var onSelf = SkillFixtures.Make(SkillFixtures.Level(2, 1, Values(("effectPoint", "-10"), ("targetType", "SELF"))));

        harmful.HasNegativeEffect.Should().BeTrue();
        onSelf.HasNegativeEffect.Should().BeFalse();
    }

    [Fact]
    public void An_area_target_is_an_area_skill_and_a_single_one_is_not()
    {
        SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("targetType", "AREA")))).IsAoe.Should().BeTrue();
        SkillFixtures.Make(SkillFixtures.Level(2, 1, Values(("targetType", "BEHIND_AURA")))).IsAoe.Should().BeTrue();
        SkillFixtures.Make(SkillFixtures.Level(3, 1, Values(("targetType", "ONE")))).IsAoe.Should().BeFalse();
    }

    [Fact]
    public void The_death_link_power_grows_as_the_attacker_loses_hp()
    {
        var world = WorldFixture.Create();
        var attacker = new TestMonster(world.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        var skill = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("power", "2")), Effects(EffectScope.General, "DeathLink")));
        attacker.CurrentHp = attacker.MaxHp;

        skill.GetPower(attacker, target: null, isPvP: false, isPvE: false).Should().Be(0, "at full HP the link gives nothing");

        attacker.CurrentHp = attacker.MaxHp / 2.0;
        skill.GetPower(attacker, target: null, isPvP: false, isPvE: false).Should().Be(2, "at half HP the link gives the power itself");
        skill.GetPower(attacker: null, target: null, isPvP: false, isPvE: false).Should().Be(2, "a null attacker has no link");
    }

    [Fact]
    public void The_hp_link_of_a_physical_attack_follows_the_target_not_the_attacker()
    {
        var world = WorldFixture.Create();
        var attacker = new TestMonster(world.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        var target = new TestMonster(world.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20584));
        var skill = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("power", "2")), Effects(EffectScope.General, "PhysicalDamageHpLink")));
        target.CurrentHp = target.MaxHp / 2.0;

        skill.GetPower(attacker, target, isPvP: false, isPvE: false).Should().Be(2);
        skill.GetPower(attacker, target: null, isPvP: false, isPvE: false).Should().Be(2, "a null target leaves the power as it is");
    }

    [Fact]
    public void An_effect_with_no_handler_yet_lets_the_level_load_and_fails_only_when_it_is_created()
    {
        var skill = SkillFixtures.Make(
            SkillFixtures.Level(1, 1, effects: Effects(EffectScope.General, "Paralyze")),
            new DatapackEffectFactory());

        skill.HasEffectType(EffectType.Paralyze).Should().BeTrue("the type comes from the catalogue, without the handler");
        var act = () => skill.GetEffects(EffectScope.General);
        act.Should().Throw<NotSupportedException>().WithMessage("*Paralyze*", "the paralysis is one of the stubs of the waves after the first");
    }

    [Fact]
    public void An_instant_effect_lands_at_once_and_adds_no_buff()
    {
        var world = WorldFixture.Create();
        var caster = PlayerFixtures.Create(world.Registry, WorldFixture.NextObjectId(), "Caster");
        var target = new TestMonster(world.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        var recorder = new EffectRecorder();
        var skill = SkillFixtures.Make(SkillFixtures.Level(1001, 1, effects: Effects(EffectScope.General, "Heal")), new RecordingEffects(recorder));

        skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);

        recorder.Calls.Should().Equal("start Heal 1001");
        target.Effects.IsEmpty.Should().BeTrue("an instant effect is never on the list");
    }

    [Fact]
    public void A_toggle_applied_to_a_target_makes_its_buff_on_the_list_with_its_continuous_effects()
    {
        var world = WorldFixture.Create();
        var caster = PlayerFixtures.Create(world.Registry, WorldFixture.NextObjectId(), "Caster");
        var target = new TestMonster(world.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        var recorder = new EffectRecorder();
        var skill = SkillFixtures.Make(
            SkillFixtures.Level(1001, 1, Values(("operateType", "T")), Effects(EffectScope.General, "Buff")),
            new RecordingEffects(recorder));

        skill.ApplyEffects(caster, target, instant: false, abnormalTime: 0);

        target.Effects.Effects.Should().ContainSingle(info => info.Skill == skill);
        recorder.Calls.Should().ContainSingle("the buff starts when it joins the list").Which.Should().Be("start Buff 1001");
    }

    [Fact]
    public void The_pve_scope_is_applied_when_a_player_hits_a_monster_and_not_otherwise()
    {
        var world = WorldFixture.Create();
        var caster = PlayerFixtures.Create(world.Registry, WorldFixture.NextObjectId(), "Caster");
        var monster = new TestMonster(world.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        var recorder = new EffectRecorder();
        var template = new Dictionary<EffectScope, IReadOnlyList<EffectTemplate>>
        {
            [EffectScope.General] = [SkillFixtures.Effect("Buff")],
            [EffectScope.Pve] = [SkillFixtures.Effect("Buff")],
        };
        var skill = SkillFixtures.Make(SkillFixtures.Level(1001, 1, Values(("operateType", "T")), template), new RecordingEffects(recorder));

        skill.ApplyEffects(caster, monster, instant: false, abnormalTime: 0);

        monster.Effects.Effects.Should().ContainSingle().Which.Effects.Should().HaveCount(2, "the general effect and the PvE one");
    }

    [Fact]
    public void A_passive_joins_the_passive_list_of_its_creature()
    {
        var world = WorldFixture.Create();
        var caster = PlayerFixtures.Create(world.Registry, WorldFixture.NextObjectId(), "Caster");
        var recorder = new EffectRecorder();
        var skill = SkillFixtures.Make(
            SkillFixtures.Level(1405, 1, Values(("operateType", "P")), new Dictionary<EffectScope, IReadOnlyList<EffectTemplate>>
            {
                [EffectScope.Passive] = [SkillFixtures.Effect("Buff")],
            }),
            new RecordingEffects(recorder));

        skill.ApplyEffects(caster, caster, self: false, passive: true, instant: false, abnormalTime: 0);

        caster.Effects.Passives.Should().ContainSingle().Which.Skill.Should().BeSameAs(skill);
        caster.Effects.Effects.Should().BeEmpty("a passive is kept apart from the buffs");
    }

    [Fact]
    public void A_passive_level_without_a_precondition_checks_true()
    {
        var world = WorldFixture.Create();
        var caster = PlayerFixtures.Create(world.Registry, WorldFixture.NextObjectId(), "Caster");
        var skill = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("operateType", "P"))));

        skill.CheckConditions(caster, target: null).Should().BeTrue();
    }

    [Fact]
    public void The_formula_skill_reads_the_same_values_as_the_skill_it_implements()
    {
        var skill = SkillFixtures.Make(SkillFixtures.Level(1, 1, Values(("power", "50"), ("magicLevel", "7"), ("activateRate", "35"),
            ("basicProperty", "MEN"), ("trait", "BLEED"), ("minChance", "20"), ("abnormalTime", "12"), ("element", "2"), ("elementPower", "9"))));


        AsFormula(skill).Power.Should().Be(50);
        AsFormula(skill).MagicLevel.Should().Be(7);
        AsFormula(skill).ActivateRate.Should().Be(35);
        AsFormula(skill).BasicProperty.Should().Be(BaseStat.Mentality);
        AsFormula(skill).TraitType.Should().Be(TraitType.Bleed);
        AsFormula(skill).MinChance.Should().Be(20);
        AsFormula(skill).AbnormalTime.Should().Be(12);
        AsFormula(skill).Element.Should().Be(2);
        AsFormula(skill).ElementPower.Should().Be(9);
    }
}
