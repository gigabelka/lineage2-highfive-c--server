using FluentAssertions;
using L2.LoginServer.GameServers;
using L2.LoginServer.Tests.Support;
using Xunit;

namespace L2.LoginServer.Tests.GameServers;

public sealed class ServerNameTableTests
{
    [Fact]
    public void The_shipped_servername_file_names_the_127_ids_of_the_reference()
    {
        var table = ServerNameTable.Load(RepositoryFiles.Of("data", "servername.xml"));

        table.Ids.Should().HaveCount(127);
        table.NameOf(1).Should().Be("Bartz");
        table.NameOf(2).Should().Be("Sieghardt");
        table.Ids.Should().BeInAscendingOrder();
    }

    [Fact]
    public void An_id_outside_the_file_has_no_name()
    {
        new ServerNameTable([new KeyValuePair<int, string>(1, "Bartz")]).NameOf(128).Should().BeNull();
    }
}
