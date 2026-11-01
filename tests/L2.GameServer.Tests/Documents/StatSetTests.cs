using FluentAssertions;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using Xunit;

namespace L2.GameServer.Tests.Documents;

public sealed class StatSetTests
{
    [Fact]
    public void An_integer_with_a_default_reads_the_value_when_it_is_set_and_the_default_when_it_is_not()
    {
        var set = new StatSet();
        set.Set("mpConsume", "12");

        set.GetInt("mpConsume", 0).Should().Be(12);
        set.GetInt("hpConsume", 7).Should().Be(7);
    }

    [Fact]
    public void A_float_is_read_at_the_reference_single_precision()
    {
        var set = new StatSet();
        set.Set("power", "1.3");

        set.GetFloat("power", 0f).Should().Be(1.3f);
        ((double)set.GetFloat("power", 0f)).Should().Be(1.2999999523162842);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("True", true)]
    [InlineData("false", false)]
    [InlineData("yes", false)]
    public void A_boolean_is_true_only_for_the_word_true(string text, bool expected)
    {
        var set = new StatSet();
        set.Set("staticReuse", text);

        set.GetBool("staticReuse", defaultValue: true).Should().Be(expected);
    }

    [Fact]
    public void An_enum_reads_its_datapack_name_and_falls_back_to_its_default_when_it_is_not_set()
    {
        var set = new StatSet();
        set.Set("trait", "BLEED");

        set.GetEnum("trait", TraitTypes.Datapack, TraitType.None).Should().Be(TraitType.Bleed);
        set.GetEnum("abnormalType", AbnormalTypes.Datapack, AbnormalType.None).Should().Be(AbnormalType.None);
    }

    [Fact]
    public void An_enum_value_that_the_datapack_does_not_name_refuses_the_element()
    {
        var set = new StatSet();
        set.Set("abnormalType", "NO_SUCH_TYPE");

        var act = () => set.GetEnum("abnormalType", AbnormalTypes.Datapack, AbnormalType.None);

        act.Should().Throw<InvalidDataException>();
    }
}
