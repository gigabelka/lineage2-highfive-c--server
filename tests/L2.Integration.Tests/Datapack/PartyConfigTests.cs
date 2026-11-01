using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Groups;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Datapack;

/// <summary>
/// The party settings read from the shipped <c>Player.ini</c> and <c>Rates.ini</c>. The shipped rate of the party experience is zero, so a party of two
/// or more shares no experience; the port keeps that value, and this test keeps it visible.
/// </summary>
public sealed class PartyConfigTests
{
    [SkippableFact]
    public void The_shipped_configuration_gives_the_party_settings_of_the_reference()
    {
        var player = Shipped("Player.ini");
        var rates = Shipped("Rates.ini");

        var settings = PartySettings.From(player, rates);

        settings.AltPartyRange.Should().Be(1500);
        settings.AltLeavePartyLeader.Should().BeFalse();
        settings.XpCutoffMethod.Should().Be(PartyExpType.Level);
        settings.XpCutoffLevel.Should().Be(20);
        settings.XpCutoffGaps.Should().Equal(new LevelGap(0, 9), new LevelGap(10, 14), new LevelGap(15, 99));
        settings.XpCutoffGapPercents.Should().Equal(100, 30, 0);
        settings.RatePartyXp.Should().Be(0);
        settings.RatePartySp.Should().Be(1);
    }

    private static IniConfigReader Shipped(string name)
    {
        var path = Path.Combine(RepositoryRoot.Value, "config", name);
        Skip.IfNot(File.Exists(path), "The shipped configuration is not in the working tree.");
        return IniConfigReader.Load(path);
    }
}
