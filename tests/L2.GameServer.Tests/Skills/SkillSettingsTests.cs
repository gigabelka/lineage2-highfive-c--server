using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Skills;
using Xunit;

namespace L2.GameServer.Tests.Skills;

public sealed class SkillSettingsTests
{
    [Fact]
    public void Without_a_file_the_settings_are_the_reference_defaults()
    {
        var settings = SkillSettings.From(IniConfigReader.Parse(string.Empty));

        settings.MaxBuffAmount.Should().Be(20);
        settings.MaxTriggeredBuffAmount.Should().Be(12);
        settings.MaxDanceAmount.Should().Be(12);
        settings.EffectTickRatio.Should().Be(666);
        settings.MinAbnormalStateSuccessRate.Should().Be(10);
        settings.MaxAbnormalStateSuccessRate.Should().Be(90);
        settings.DurationOverrides.Should().BeEmpty();
        settings.ReuseOverrides.Should().BeEmpty();
    }

    [Fact]
    public void A_duration_list_is_read_only_when_its_switch_is_on()
    {
        const string text = """
            EnableModifySkillDuration = True
            SkillDurationList = 264,3660;265,1200
            """;

        var settings = SkillSettings.From(IniConfigReader.Parse(text));

        settings.DurationOverrides.Should().Equal(new Dictionary<int, int> { [264] = 3660, [265] = 1200 });
    }

    [Fact]
    public void A_duration_list_is_ignored_while_its_switch_is_off()
    {
        const string text = """
            EnableModifySkillDuration = False
            SkillDurationList = 264,3660
            """;

        SkillSettings.From(IniConfigReader.Parse(text)).DurationOverrides.Should().BeEmpty();
    }

    [Fact]
    public void A_list_that_goes_on_to_the_next_line_is_read_whole()
    {
        const string text = """
            EnableModifySkillReuse = True
            SkillReuseList = 264,3660;\
            265,1200;\
            266,30
            """;

        SkillSettings.From(IniConfigReader.Parse(text)).ReuseOverrides.Should().HaveCount(3, "the file continues each line with a backslash");
    }

    [Fact]
    public void An_entry_that_is_not_an_id_and_a_value_refuses_the_file()
    {
        const string text = """
            EnableModifySkillDuration = True
            SkillDurationList = 264;3660
            """;

        var act = () => SkillSettings.From(IniConfigReader.Parse(text));

        act.Should().Throw<InvalidDataException>().WithMessage("*SkillDurationList*");
    }

    [Fact]
    public void The_limits_and_the_tick_ratio_are_read_from_the_file()
    {
        const string text = """
            MaxBuffAmount = 24
            MaxTriggeredBuffAmount = 8
            MaxDanceAmount = 6
            EffectTickRatio = 1000
            MinAbnormalStateSuccessRate = 5
            MaxAbnormalStateSuccessRate = 95
            """;

        var settings = SkillSettings.From(IniConfigReader.Parse(text));

        settings.MaxBuffAmount.Should().Be(24);
        settings.MaxTriggeredBuffAmount.Should().Be(8);
        settings.MaxDanceAmount.Should().Be(6);
        settings.EffectTickRatio.Should().Be(1000);
        settings.MinAbnormalStateSuccessRate.Should().Be(5);
        settings.MaxAbnormalStateSuccessRate.Should().Be(95);
    }
}
