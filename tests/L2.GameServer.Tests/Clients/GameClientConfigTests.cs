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
        var config = GameClientConfig.From(IniConfigReader.Parse("", "GameServer.ini"));

        config.EndPoint.Should().Be(new IPEndPoint(IPAddress.Any, 7777));
        config.ProtocolRevisions.Should().Equal(267, 268, 271, 273);
        config.PacketEncryption.Should().BeFalse();
    }

    [Fact]
    public void The_protocol_list_splits_on_semicolons_and_the_port_and_address_are_read()
    {
        var config = GameClientConfig.From(IniConfigReader.Parse(
            "GameserverHostname = 127.0.0.1\nGameserverPort = 7800\nAllowedProtocolRevisions = 268;273\nPacketEncryption = False\n",
            "GameServer.ini"));

        config.EndPoint.Should().Be(new IPEndPoint(IPAddress.Loopback, 7800));
        config.ProtocolRevisions.Should().Equal(268, 273);
    }

    [Fact]
    public void A_star_hostname_means_every_interface()
    {
        var config = GameClientConfig.From(IniConfigReader.Parse("GameserverHostname = *\n", "GameServer.ini"));

        config.EndPoint.Address.Should().Be(IPAddress.Any);
    }
}
