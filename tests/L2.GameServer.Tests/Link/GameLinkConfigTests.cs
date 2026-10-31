using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Link;
using Xunit;

namespace L2.GameServer.Tests.Link;

public sealed class GameLinkConfigTests
{
    [Fact]
    public void The_shipped_address_table_ends_with_the_catch_all_on_the_root_address()
    {
        var table = GameLinkConfig.LoadAddresses(RepositoryConfig());

        table.Should().HaveCount(7, "the default file defines six subnets, and the catch-all follows them");
        table[^1].Should().Be(("0.0.0.0/0", "127.0.0.1"));
    }

    [Fact]
    public void The_server_list_type_names_map_to_their_bits()
    {
        var config = GameLinkConfig.From(
            IniConfigReader.Parse("ServerListType = Normal, Event\nRequestServerID = 3\n", "GameServer.ini"),
            IniConfigReader.Parse("ServerGMOnly = True\n", "General.ini"),
            linkPort: 9014,
            configDirectory: RepositoryConfig());

        config.ServerListType.Should().Be(0x01 | 0x20, "Normal is 0x01 and Event is 0x20; the reference ignores unknown names");
        config.RequestServerId.Should().Be(3);
        config.GmOnly.Should().BeTrue();
        config.LinkPort.Should().Be(9014);
    }

    private static string RepositoryConfig()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "L2.sln")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "config");
    }
}
