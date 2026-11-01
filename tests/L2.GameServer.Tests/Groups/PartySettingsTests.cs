using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Groups;
using Xunit;

namespace L2.GameServer.Tests.Groups;

public sealed class PartySettingsTests
{
    private static IniConfigReader Ini(string text) => IniConfigReader.Parse(text);

    [Fact]
    public void Without_any_key_the_settings_are_the_reference_defaults()
    {
        var settings = PartySettings.From(Ini(string.Empty), Ini(string.Empty));

        settings.AltPartyRange.Should().Be(1500);
        settings.AltLeavePartyLeader.Should().BeFalse();
        settings.XpCutoffMethod.Should().Be(PartyExpType.Level);
        settings.XpCutoffPercent.Should().Be(3);
        settings.XpCutoffLevel.Should().Be(20);
        settings.XpCutoffGaps.Should().Equal(new LevelGap(0, 9), new LevelGap(10, 14), new LevelGap(15, 99));
        settings.XpCutoffGapPercents.Should().Equal(100, 30, 0);
        settings.RatePartyXp.Should().Be(1);
        settings.RatePartySp.Should().Be(1);
    }

    [Fact]
    public void The_keys_of_the_two_files_are_read_into_their_settings()
    {
        var player = Ini(
            """
            AltPartyRange = 900
            AltLeavePartyLeader = True
            PartyXpCutoffMethod = highfive
            PartyXpCutoffGaps = 0,4;5,99
            PartyXpCutoffGapPercent = 50;0
            """);
        var rates = Ini("RatePartyXp = 0\nRatePartySp = 2.5\n");

        var settings = PartySettings.From(player, rates);

        settings.AltPartyRange.Should().Be(900);
        settings.AltLeavePartyLeader.Should().BeTrue();
        settings.XpCutoffMethod.Should().Be(PartyExpType.HighFive, "the method name is read whatever its case");
        settings.XpCutoffGaps.Should().Equal(new LevelGap(0, 4), new LevelGap(5, 99));
        settings.XpCutoffGapPercents.Should().Equal(50, 0);
        settings.RatePartyXp.Should().Be(0);
        settings.RatePartySp.Should().Be(2.5);
    }

    [Fact]
    public void A_gap_list_and_a_percentage_list_of_different_lengths_are_refused()
    {
        var player = Ini("PartyXpCutoffGaps = 0,9;10,14\nPartyXpCutoffGapPercent = 100;30;0\n");

        var act = () => PartySettings.From(player, Ini(string.Empty));

        act.Should().Throw<InvalidDataException>().WithMessage("*2 gaps*3 percentages*");
    }

    [Fact]
    public void An_unknown_cutoff_method_is_refused()
    {
        var player = Ini("PartyXpCutoffMethod = sometimes\n");

        var act = () => PartySettings.From(player, Ini(string.Empty));

        act.Should().Throw<InvalidDataException>().WithMessage("*sometimes*");
    }
}
