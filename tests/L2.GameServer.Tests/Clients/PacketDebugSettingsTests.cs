using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Clients;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Clients;

/// <summary>The packet-debug switches of the shipped <c>Development.ini</c>: unknown packets on, the others off, and the excluded list.</summary>
public sealed class PacketDebugSettingsTests
{
    [Fact]
    public void The_shipped_file_turns_on_only_the_unknown_packet_log_and_excludes_the_frequent_packets()
    {
        var settings = PacketDebugSettings.From(IniConfigReader.Load(Path.Combine(RepositoryPaths.ConfigDirectory, "Development.ini")));

        settings.DebugClientPackets.Should().BeFalse();
        settings.DebugExClientPackets.Should().BeFalse();
        settings.DebugServerPackets.Should().BeFalse();
        settings.DebugUnknownPackets.Should().BeTrue();
        settings.IsLogged("MoveToLocation").Should().BeFalse();
        settings.IsLogged("ValidatePosition").Should().BeFalse();
        settings.IsLogged("UserInfo").Should().BeFalse();
        settings.IsLogged("CharSelected").Should().BeTrue();
    }

    [Fact]
    public void A_switch_can_be_turned_on_in_a_file()
    {
        var settings = PacketDebugSettings.From(IniConfigReader.Parse(
            "DebugClientPackets = True\nDebugServerPackets = True\nDebugUnknownPackets = False\nExcludedPacketList = UserInfo, CharSelected"));

        settings.DebugClientPackets.Should().BeTrue();
        settings.DebugServerPackets.Should().BeTrue();
        settings.DebugUnknownPackets.Should().BeFalse();
        settings.IsLogged("userinfo").Should().BeFalse("the list ignores case");
        settings.IsLogged("NpcHtmlMessage").Should().BeTrue();
    }
}
