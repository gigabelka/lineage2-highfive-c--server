using FluentAssertions;
using L2.Integration.Tests.GameServer.Support;
using L2.Integration.Tests.LoginServer.Support;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The client side of the game half over loopback sockets, before any character exists: the protocol check, the play request to the login half,
/// and the packets the server ignores. Nothing here needs the database.
/// </summary>
public sealed class GameHandshakeTests
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400);

    [Fact]
    public async Task A_client_declaring_an_allowed_revision_gets_a_key_packet_with_result_one_and_the_id_of_the_link()
    {
        await using var game = GameStack.Start(serverId: 2);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        await client.SendAsync(GamePackets.ProtocolVersion(273));

        var reply = GamePackets.ReadKeyReply(await client.ReceiveAsync());
        reply.Result.Should().Be(1, "273 is in the shipped list of allowed revisions");
        reply.Key.Should().HaveCount(8);
        reply.EncryptionFlag.Should().Be(0, "the game cipher is not wired in this build");
        reply.ServerId.Should().Be(2, "the key packet carries the id the link holds");
    }

    [Fact]
    public async Task A_client_declaring_a_refused_revision_gets_result_zero_and_is_disconnected()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        await client.SendAsync(GamePackets.ProtocolVersion(999));

        GamePackets.ReadKeyReply(await client.ReceiveAsync()).Result.Should().Be(0, "999 is not in the list");
        (await client.TryReceiveAsync()).Should().BeNull("the connection closes after the refusal");
    }

    [Fact]
    public async Task A_ping_from_a_newer_client_is_closed_without_a_reply()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        await client.SendAsync(GamePackets.ProtocolVersion(-2));

        (await client.TryReceiveAsync()).Should().BeNull("the reference disconnects a ping at once");
    }

    [Fact]
    public async Task An_AuthLogin_before_the_protocol_is_accepted_disconnects_the_client()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        await client.SendAsync(GamePackets.AuthLogin("alice", 1, 2, 3, 4));

        (await client.TryReceiveAsync()).Should().BeNull("a client that did not pass the protocol check is disconnected");
        game.Link.AuthRequests.Should().BeEmpty("the login half is not asked");
    }

    [Fact]
    public async Task An_unknown_opcode_is_ignored_and_the_connection_keeps_working()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        await client.SendAsync(GamePackets.Unknown(0x33));
        await client.SendAsync(GamePackets.ProtocolVersion(273));

        GamePackets.ReadKeyReply(await client.ReceiveAsync()).Result.Should().Be(1, "the packet after the unknown one is still answered");
    }

    [Fact]
    public async Task An_unknown_extended_packet_is_ignored_and_the_connection_keeps_working()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        await client.SendAsync(GamePackets.Extended(0x0051));
        await client.SendAsync(GamePackets.ProtocolVersion(273));

        GamePackets.ReadKeyReply(await client.ReceiveAsync()).Result.Should().Be(1, "an extended packet that is not in the table is ignored");
    }

    [Fact]
    public async Task A_play_request_reaches_the_login_half_with_the_name_lower_cased_and_the_keys_in_order()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        await client.ReceiveAsync();

        await client.SendAsync(GamePackets.AuthLogin("Alice", playKey1: 11, playKey2: 22, loginKey1: 33, loginKey2: 44));

        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the play check to reach the login half");
        game.Link.AuthRequests[0].Should().Be(("alice", 11, 22, 33, 44));
    }

    [Fact]
    public async Task An_accepted_play_request_tells_the_login_half_the_account_is_in_game_and_stops_the_protocol_answers()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        await client.ReceiveAsync();
        await client.SendAsync(GamePackets.AuthLogin("alice", 11, 22, 33, 44));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the play check to reach the login half");

        game.Link.Respond("alice", accepted: true);

        await Wait.UntilAsync(() => game.Link.InGame.Contains("alice"), "PlayerInGame to reach the login half");
        (await client.ReceiveAsync())[0].Should().Be(CharacterPackets.CharacterSelectionInfo, "the accepted client is sent its character list");
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        await FluentActions.Awaiting(() => client.TryReceiveAsync(Quiet)).Should().ThrowAsync<TimeoutException>(
            "an authenticated client is no longer answered to its protocol packets");
    }

    [Fact]
    public async Task A_refused_play_request_gets_LoginFail_then_the_connection_closes_and_the_account_is_logged_out()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        await client.ReceiveAsync();
        await client.SendAsync(GamePackets.AuthLogin("alice", 11, 22, 33, 44));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the play check to reach the login half");

        game.Link.Respond("alice", accepted: false);

        GamePackets.ReadLoginFailReason(await client.ReceiveAsync()).Should().Be(1, "SystemErrorLoginLater is sent before the close");
        (await client.TryReceiveAsync()).Should().BeNull("the connection closes after LoginFail");
        game.Link.Logouts.Should().ContainSingle().Which.Should().Be("alice");
    }

    [Fact]
    public async Task A_second_client_with_an_account_already_on_this_server_is_disconnected_and_the_login_half_is_asked_once()
    {
        await using var game = GameStack.Start();
        await using var first = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await first.SendAsync(GamePackets.ProtocolVersion(273));
        await first.ReceiveAsync();
        await first.SendAsync(GamePackets.AuthLogin("alice", 11, 22, 33, 44));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the first play check to reach the login half");

        await using var second = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await second.SendAsync(GamePackets.ProtocolVersion(273));
        await second.ReceiveAsync();
        await second.SendAsync(GamePackets.AuthLogin("alice", 55, 66, 77, 88));

        (await second.TryReceiveAsync()).Should().BeNull("the account is already waiting on this server");
        game.Link.AuthRequests.Should().HaveCount(1, "the login half is not asked about the second client");
    }

    [Fact]
    public async Task A_client_whose_play_check_cannot_be_sent_is_disconnected()
    {
        await using var game = GameStack.Start();
        game.Link.IsUp = false;
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        await client.ReceiveAsync();

        await client.SendAsync(GamePackets.AuthLogin("alice", 11, 22, 33, 44));

        (await client.TryReceiveAsync()).Should().BeNull("with the link down the check cannot be asked, and the client is not left waiting");
        game.Link.AuthRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task A_client_that_leaves_while_waiting_releases_its_account_so_that_the_next_client_can_log_in()
    {
        await using var game = GameStack.Start();
        var first = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await first.SendAsync(GamePackets.ProtocolVersion(273));
        await first.ReceiveAsync();
        await first.SendAsync(GamePackets.AuthLogin("alice", 11, 22, 33, 44));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the first play check to reach the login half");

        await first.DisposeAsync();
        await Wait.UntilAsync(() => game.Link.Logouts.Contains("alice"), "the login half to hear that the account left");

        await using var second = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await second.SendAsync(GamePackets.ProtocolVersion(273));
        await second.ReceiveAsync();
        await second.SendAsync(GamePackets.AuthLogin("alice", 55, 66, 77, 88));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 2, "the second play check to reach the login half");
    }

    [Fact]
    public async Task An_accepted_client_that_leaves_is_logged_out_of_the_login_half()
    {
        await using var game = GameStack.Start();
        var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        await client.ReceiveAsync();
        await client.SendAsync(GamePackets.AuthLogin("alice", 11, 22, 33, 44));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the play check to reach the login half");
        game.Link.Respond("alice", accepted: true);
        await Wait.UntilAsync(() => game.Link.InGame.Contains("alice"), "PlayerInGame to reach the login half");

        await client.DisposeAsync();

        await Wait.UntilAsync(() => game.Link.Logouts.Contains("alice"), "PlayerLogout to reach the login half");
    }

    [Fact]
    public async Task An_answer_for_an_account_that_is_not_waiting_changes_nothing()
    {
        await using var game = GameStack.Start();

        game.Link.Respond("nobody", accepted: true);
        game.Link.Respond("nobody", accepted: false);

        game.Link.InGame.Should().BeEmpty();
        game.Link.Logouts.Should().BeEmpty();
    }
}
