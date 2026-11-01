using FluentAssertions;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using Xunit;

namespace L2.GameServer.Tests.Skills;

public sealed class SkillEnumsTests
{
    [Fact]
    public void Every_abnormal_type_has_a_datapack_name_that_parses_back_to_it()
    {
        foreach (var type in Enum.GetValues<AbnormalType>())
        {
            AbnormalTypes.Datapack.Parse(AbnormalTypes.Datapack.NameOf(type)).Should().Be(type);
        }

        Enum.GetValues<AbnormalType>().Should().HaveCount(337, "the reference's AbnormalType has 337 members");
    }

    [Fact]
    public void The_datapack_name_of_an_abnormal_type_is_the_reference_spelling()
    {
        AbnormalTypes.Datapack.Parse("ATTACK_SPEED_UP_BOW").Should().Be(AbnormalType.AttackSpeedUpBow);
        AbnormalTypes.Datapack.Parse("HP_RECOVER").Should().Be(AbnormalType.HpRecover);
        AbnormalTypes.Datapack.Parse("NONE").Should().Be(AbnormalType.None);
    }

    [Fact]
    public void Parsing_a_name_is_exact_and_refuses_a_name_in_another_case()
    {
        AbnormalTypes.Datapack.TryParse("hp_recover", out _).Should().BeFalse("the datapack writes the names in upper case, and the reference matches them as written");
        var act = () => AbnormalTypes.Datapack.Parse("NOT_A_TYPE");
        act.Should().Throw<InvalidDataException>().WithMessage("*NOT_A_TYPE*");
    }

    [Fact]
    public void The_counts_of_the_reference_enums_are_the_ones_the_plan_now_records()
    {
        Enum.GetValues<TargetType>().Should().HaveCount(38, "the reference has 38 target types; PLAN.md said 37");
        Enum.GetValues<AffectScope>().Should().HaveCount(15, "the reference has 15 affect scopes; PLAN.md said 14");
        Enum.GetValues<AffectObject>().Should().HaveCount(10, "the reference has 10 affect objects; PLAN.md said 9");
        Enum.GetValues<EffectType>().Should().HaveCount(42, "the reference has 42 effect types; docs/18 says 40");
        Enum.GetValues<EffectFlagKind>().Should().HaveCount(22, "the reference has 22 effect flags, the first of them NONE");
        Enum.GetValues<SkillFinishType>().Should().HaveCount(3);
    }

    [Fact]
    public void The_single_affect_scope_is_named_so_that_no_identifier_contains_a_type_name()
    {
        AffectScopes.Datapack.Parse("SINGLE").Should().Be(AffectScope.SingleTarget);
    }

    [Fact]
    public void The_trait_names_are_the_reference_names_in_the_reference_order()
    {
        Enum.GetValues<TraitType>().Should().HaveCount(42);
        TraitTypes.Datapack.Parse("BUG_WEAKNESS").Should().Be(TraitType.BugWeakness);
        TraitTypes.Datapack.Parse("UNK_8").Should().Be(TraitType.Unk8, "the reference's UNK_8 is the member the port names Unk8");
        TraitTypes.Datapack.Parse("DUALDAGGER").Should().Be(TraitType.DualDagger);
        TraitTypes.Datapack.Parse("DEATH").Should().Be(TraitType.Death);
    }

    [Theory]
    [InlineData("STR", BaseStat.Strength)]
    [InlineData("INT", BaseStat.Intelligence)]
    [InlineData("DEX", BaseStat.Dexterity)]
    [InlineData("WIT", BaseStat.Wittiness)]
    [InlineData("CON", BaseStat.Constitution)]
    [InlineData("MEN", BaseStat.Mentality)]
    public void A_base_stat_name_is_the_attribute_it_stands_for(string name, BaseStat expected)
    {
        BaseStatNames.Datapack.Parse(name).Should().Be(expected);
    }

    [Fact]
    public void The_flying_kinds_are_the_four_of_the_reference()
    {
        FlyTypes.Datapack.Parse("THROW_UP").Should().Be(FlyType.ThrowUp);
        FlyTypes.Datapack.Parse("CHARGE").Should().Be(FlyType.Charge);
    }

    [Fact]
    public void A_names_table_must_match_its_enum_one_for_one()
    {
        var tooFew = () => new DatapackNames<FlyType>(["THROW_UP", "CHARGE"]);
        tooFew.Should().Throw<ArgumentException>();

        var repeated = () => new DatapackNames<FlyType>(["THROW_UP", "THROW_UP", "DUMMY", "CHARGE"]);
        repeated.Should().Throw<ArgumentException>();
    }

    [Theory]
    //                       operate  active continuous selfContinuous passive toggle channelling
    [InlineData(SkillOperateType.A1, true, false, false, false, false, false)]
    [InlineData(SkillOperateType.A2, true, true, false, false, false, false)]
    [InlineData(SkillOperateType.A3, true, false, true, false, false, false)]
    [InlineData(SkillOperateType.A4, true, true, false, false, false, false)]
    [InlineData(SkillOperateType.Ca1, true, false, false, false, false, true)]
    [InlineData(SkillOperateType.Ca5, true, false, false, false, false, true)]
    [InlineData(SkillOperateType.Da1, true, false, false, false, false, false)]
    [InlineData(SkillOperateType.Da2, true, true, false, false, false, false)]
    [InlineData(SkillOperateType.P, false, false, false, true, false, false)]
    [InlineData(SkillOperateType.T, false, false, false, false, true, false)]
    public void The_operate_type_predicates_answer_their_own_question(SkillOperateType type, bool active, bool continuous, bool selfContinuous,
        bool passive, bool toggle, bool channelling)
    {
        type.IsActive().Should().Be(active);
        type.IsContinuous().Should().Be(continuous);
        type.IsSelfContinuous().Should().Be(selfContinuous);
        type.IsPassive().Should().Be(passive);
        type.IsToggle().Should().Be(toggle);
        type.IsChanneling().Should().Be(channelling);
    }

    [Fact]
    public void An_effect_flag_mask_is_one_shifted_by_the_flag_position_as_the_reference_computes_it()
    {
        EffectFlagMask.Of(EffectFlagKind.None).Should().Be(1);
        EffectFlagMask.Of(EffectFlagKind.Rooted).Should().Be(1 << 13);
        EffectFlagMask.Of(new[] { EffectFlagKind.Rooted, EffectFlagKind.Invul }).Should().Be((1 << 13) | (1 << 17));
    }
}
