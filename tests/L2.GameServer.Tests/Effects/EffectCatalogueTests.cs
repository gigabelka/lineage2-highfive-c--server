using FluentAssertions;
using L2.GameServer.Documents;
using L2.GameServer.Documents.Registries;
using L2.GameServer.Effects;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

public sealed class EffectCatalogueTests
{
    [Fact]
    public void The_catalogue_holds_the_165_handlers_of_the_reference_and_the_registry_names_each_of_them()
    {
        EffectCatalogue.Count.Should().Be(165, "the reference has 165 effect handler classes");
        EffectRegistry.Count.Should().Be(EffectCatalogue.Count, "the two tables name the same handlers");
        EffectCatalogue.Names.Should().OnlyContain(name => EffectRegistry.Find(name) != null, "the registry names every catalogue entry");
    }

    [Fact]
    public void The_number_of_instant_effects_is_the_one_the_reference_classes_declare()
    {
        EffectCatalogue.Names.Count(name => EffectCatalogue.Find(name).IsInstant).Should().Be(101, "101 classes return true from isInstant");
    }

    [Fact]
    public void A_damaging_effect_is_a_physical_attack_and_instant()
    {
        var backstab = EffectCatalogue.Find("Backstab");

        backstab.Type.Should().Be(EffectType.PhysicalAttack);
        backstab.IsInstant.Should().BeTrue();
        backstab.Flags.Should().BeEmpty();
    }

    [Fact]
    public void A_subclass_of_a_buff_takes_its_parent_type_when_it_does_not_declare_one()
    {
        var immobile = EffectCatalogue.Find("ImmobileBuff");

        immobile.Type.Should().Be(EffectType.Buff, "ImmobileBuff extends Buff and declares no type of its own");
        immobile.IsInstant.Should().BeFalse();
    }

    [Fact]
    public void A_root_effect_sets_the_rooted_flag_and_a_stun_sets_the_stunned_one()
    {
        EffectCatalogue.Find("Root").Flags.Should().Equal(EffectFlagKind.Rooted);
        EffectCatalogue.Find("Stun").Flags.Should().Equal(EffectFlagKind.Stunned);
    }

    [Fact]
    public void An_invincibility_effect_sets_the_invulnerability_flag()
    {
        EffectCatalogue.Find("Invincible").Flags.Should().Contain(EffectFlagKind.Invul);
    }

    [Fact]
    public void The_number_of_effects_that_set_a_flag_is_the_one_the_reference_classes_declare()
    {
        EffectCatalogue.Names.Count(name => EffectCatalogue.Find(name).Flags.Length > 0).Should().Be(24, "24 classes override getEffectFlags");
    }

    [Fact]
    public void A_name_the_reference_does_not_have_is_refused()
    {
        var act = () => EffectCatalogue.Find("NoSuchEffect");

        act.Should().Throw<KeyNotFoundException>().WithMessage("*NoSuchEffect*");
    }
}

public sealed class EffectFuncsTests
{
    [Theory]
    [InlineData("add", 30)]
    [InlineData("sub", 30)]
    [InlineData("mul", 20)]
    [InlineData("div", 20)]
    [InlineData("set", 0)]
    [InlineData("share", 30)]
    public void A_function_without_an_order_takes_the_order_of_its_operation(string operation, int order)
    {
        var function = EffectFuncs.Create(new FuncTemplate(operation, "pAtk", -1, 10, null, null), owner: "owner");

        function.Order.Should().Be(order, "the reference's StatFunction table");
        function.Stat.Should().Be(Stat.PowerAttack);
        function.Value.Should().Be(10);
        function.Owner.Should().Be("owner");
    }

    [Fact]
    public void A_function_with_an_order_keeps_the_order_the_datapack_gives()
    {
        var function = EffectFuncs.Create(new FuncTemplate("add", "pAtk", 64, 10, null, null), owner: this);

        function.Order.Should().Be(64);
    }

    [Theory]
    [InlineData("enchant")]
    [InlineData("enchanthp")]
    public void An_enchant_function_is_built_by_the_items_and_not_by_the_effect_factory(string operation)
    {
        var act = () => EffectFuncs.Create(new FuncTemplate(operation, "pAtk", -1, 10, null, null), owner: this);

        act.Should().Throw<InvalidOperationException>().WithMessage("*EnchantFuncs*");
    }

    [Fact]
    public void A_function_with_a_condition_is_evaluated_when_the_statistic_is_calculated()
    {
        var condition = new ConditionCheck(ConditionScope.Player, "level", "40");
        var function = EffectFuncs.Create(new FuncTemplate("add", "pAtk", -1, 10, condition, null), owner: this);
        var world = WorldFixture.Create();
        var level40 = new TestMonster(world.Registry, 1, NpcFixtures.Mob(99004));
        var level30 = new TestMonster(world.Registry, 2, NpcFixtures.Template(99005, level: 30));

        function.Calc(level40, null, null, 100).Should().Be(110);
        function.Calc(level30, null, null, 100).Should().Be(100);
    }

    [Fact]
    public void A_stat_the_datapack_does_not_name_refuses_the_function()
    {
        var act = () => EffectFuncs.Create(new FuncTemplate("add", "noSuchStat", -1, 10, null, null), owner: this);

        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void An_operation_the_datapack_does_not_know_refuses_the_function()
    {
        var act = () => EffectFuncs.Create(new FuncTemplate("xor", "pAtk", -1, 10, null, null), owner: this);

        act.Should().Throw<InvalidDataException>().WithMessage("*xor*");
    }
}
