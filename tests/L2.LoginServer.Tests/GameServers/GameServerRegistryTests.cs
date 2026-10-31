using System.Net;
using FluentAssertions;
using L2.Commons.Ids;
using L2.LoginServer.GameServers;
using L2.Network.Link;
using Xunit;

namespace L2.LoginServer.Tests.GameServers;

/// <remarks>
/// The attach and detach calls pass <c>null</c> for the link. The registry only compares the link by identity, so a null link
/// exercises the same decisions without a socket.
/// </remarks>
public sealed class GameServerRegistryTests
{
    private static readonly byte[] HexA = HexId.FromHex("1a2b");
    private static readonly byte[] HexB = HexId.FromHex("3c4d");

    private static GameServerRegistry Create(int[] ids, params GameServerRow[] rows)
    {
        var names = new ServerNameTable(ids.Select(id => new KeyValuePair<int, string>(id, $"Server {id}")));
        var registry = new GameServerRegistry(names);
        registry.Load(rows);
        return registry;
    }

    [Fact]
    public void An_unknown_id_registers_when_new_servers_are_accepted()
    {
        var registry = Create([1, 2, 3]);

        var result = registry.Register(3, HexA, acceptNewGameServer: true, acceptAlternateId: true);

        result.Info!.Id.Should().Be(3);
        result.IsNew.Should().BeTrue();
    }

    [Fact]
    public void An_unknown_id_is_refused_when_new_servers_are_not_accepted()
    {
        var registry = Create([1, 2, 3]);

        var result = registry.Register(3, HexA, acceptNewGameServer: false, acceptAlternateId: true);

        result.Info.Should().BeNull();
        result.Refusal.Should().Be(LoginServerFailReason.WrongHexId);
    }

    [Fact]
    public void A_different_hex_takes_the_lowest_free_id_when_an_alternative_is_allowed()
    {
        var registry = Create([1, 2, 3], new GameServerRow(1, "1a2b", string.Empty));

        var result = registry.Register(1, HexB, acceptNewGameServer: true, acceptAlternateId: true);

        result.Info!.Id.Should().Be(2);
        result.IsNew.Should().BeTrue("the alternative is a new row");
    }

    [Fact]
    public void A_different_hex_is_refused_without_an_alternative()
    {
        var registry = Create([1, 2], new GameServerRow(1, "1a2b", string.Empty));

        var result = registry.Register(1, HexB, acceptNewGameServer: true, acceptAlternateId: false);

        result.Refusal.Should().Be(LoginServerFailReason.WrongHexId);
    }

    [Fact]
    public void A_different_hex_is_refused_when_no_id_is_free()
    {
        var registry = Create([1], new GameServerRow(1, "1a2b", string.Empty));

        var result = registry.Register(1, HexB, acceptNewGameServer: true, acceptAlternateId: true);

        result.Refusal.Should().Be(LoginServerFailReason.NoFreeId);
    }

    [Fact]
    public void A_server_that_is_already_linked_cannot_register_twice()
    {
        var registry = Create([1], new GameServerRow(1, "1a2b", string.Empty));
        var first = registry.Register(1, HexA, acceptNewGameServer: true, acceptAlternateId: true);
        registry.Attach(first.Info!, null!, 7777, 100, []);

        var second = registry.Register(1, HexA, acceptNewGameServer: true, acceptAlternateId: true);

        second.Refusal.Should().Be(LoginServerFailReason.AlreadyLoggedIn);
    }

    [Fact]
    public void A_down_server_refuses_every_client()
    {
        var registry = Create([1], new GameServerRow(1, "1a2b", string.Empty));

        registry.CanLogin(1, accessLevel: 9).Should().BeFalse();
    }

    [Fact]
    public void A_gm_only_or_full_server_admits_only_access_above_zero()
    {
        var registry = Create([1], new GameServerRow(1, "1a2b", string.Empty));
        var info = registry.Register(1, HexA, acceptNewGameServer: true, acceptAlternateId: true).Info!;
        registry.Attach(info, null!, 7777, maxPlayers: 100, []);
        registry.ApplyStatus(info, [(ServerStatusAttributes.Status, (int)GameServerStatus.Normal)]);
        registry.CanLogin(1, accessLevel: 0).Should().BeTrue();

        registry.ApplyStatus(info, [(ServerStatusAttributes.Status, (int)GameServerStatus.GmOnly)]);

        registry.CanLogin(1, accessLevel: 0).Should().BeFalse();
        registry.CanLogin(1, accessLevel: 1).Should().BeTrue();
    }

    [Fact]
    public void The_address_is_the_first_matching_entry_and_loopback_otherwise()
    {
        var registry = Create([1, 2], new GameServerRow(1, "1a2b", string.Empty), new GameServerRow(2, "3c4d", string.Empty));
        var linked = registry.Register(1, HexA, acceptNewGameServer: true, acceptAlternateId: true).Info!;
        registry.Attach(linked, null!, 7777, 100,
        [
            new HostEntry(Subnet.Parse("10.0.0.0/8"), "10.0.0.5"),
            new HostEntry(Subnet.Parse("0.0.0.0/0"), "1.2.3.4"),
        ]);

        var entries = registry.Entries(IPAddress.Parse("10.9.9.9"));

        entries[0].Address.Should().Be("10.0.0.5");
        registry.Entries(IPAddress.Parse("192.168.1.1"))[0].Address.Should().Be("1.2.3.4");
        entries[1].Address.Should().Be("127.0.0.1", "server 2 has no address table, so the reference falls back to loopback");
    }

    [Fact]
    public void Detaching_a_link_releases_the_accounts_it_reported()
    {
        var registry = Create([1], new GameServerRow(1, "1a2b", string.Empty));
        var info = registry.Register(1, HexA, acceptNewGameServer: true, acceptAlternateId: true).Info!;
        registry.Attach(info, null!, 7777, 100, []);
        registry.AddPlayers(info, ["alice"]);

        registry.Detach(info, null!);

        info.IsAuthed.Should().BeFalse();
        info.PlayerCount.Should().Be(0);
        registry.CanLogin(1, accessLevel: 9).Should().BeFalse();
    }
}
