using System.Net;
using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Clients;
using Xunit;

namespace L2.GameServer.Tests.Clients;

public sealed class GameClientConfigTests
{
    [Fact]
    public void A_file_without_the_client_keys_takes_the_reference_defaults()
    {
        var config = GameClientConfig.From(IniConfigReader.Parse("", "GameServer.ini"), IniConfigReader.Parse("", "Player.ini"));

        config.EndPoint.Should().Be(new IPEndPoint(IPAddress.Any, 7777));
        config.ProtocolRevisions.Should().Equal(267, 268, 271, 273);
        config.PacketEncryption.Should().BeFalse();
        config.MaxCharactersPerAccount.Should().Be(7, "the reference's CharMaxNumber default");
        config.DeleteCharAfterDays.Should().Be(1, "the reference's DeleteCharAfterDays default");
    }

    [Fact]
    public void The_character_keys_are_read_from_their_files()
    {
        var config = GameClientConfig.From(
            IniConfigReader.Parse("CharMaxNumber = 3\n", "GameServer.ini"),
            IniConfigReader.Parse("DeleteCharAfterDays = 0\n", "Player.ini"));

        config.MaxCharactersPerAccount.Should().Be(3);
        config.DeleteCharAfterDays.Should().Be(0, "0 removes a deleted character at once");
    }

    [Fact]
    public void The_protocol_list_splits_on_semicolons_and_the_port_and_address_are_read()
    {
        var config = GameClientConfig.From(
            IniConfigReader.Parse("GameserverHostname = 127.0.0.1\nGameserverPort = 7800\nAllowedProtocolRevisions = 268;273\nPacketEncryption = False\n", "GameServer.ini"),
            IniConfigReader.Parse("", "Player.ini"));

        config.EndPoint.Should().Be(new IPEndPoint(IPAddress.Loopback, 7800));
        config.ProtocolRevisions.Should().Equal(268, 273);
    }

    [Fact]
    public void A_star_hostname_means_every_interface()
    {
        var config = GameClientConfig.From(IniConfigReader.Parse("GameserverHostname = *\n", "GameServer.ini"), IniConfigReader.Parse("", "Player.ini"));

        config.EndPoint.Address.Should().Be(IPAddress.Any);
    }
}
