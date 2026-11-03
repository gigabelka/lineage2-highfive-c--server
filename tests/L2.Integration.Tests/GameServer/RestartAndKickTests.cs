using FluentAssertions;
using L2.GameServer.Characters;
using L2.Integration.Tests.GameServer.Support;
using L2.Integration.Tests.LoginServer.Support;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The return to the character selection and the kick from the login half, over loopback sockets. A character that returns to the selection leaves the
/// world saved, and its account stays in game. A kick releases the account, disconnects its client and saves its character. The characters are in memory,
/// as in the enter-world tests, so nothing here needs the database.
/// </summary>
public sealed class RestartAndKickTests
{
    [Fact]
    public async Task A_character_in_the_world_returns_to_the_selection_saved_and_its_account_stays_in_game()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn") with { X = 1000, Y = 2000, Z = -100 });
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(CharacterPackets.RequestRestart());

        CharacterPackets.ReadRestartResponse(await client.ReceiveAsync()).Should().BeTrue("the character may return to the selection");
        CharacterPackets.ReadCharacterList(await client.ReceiveAsync()).Characters.Should().ContainSingle(character => character.Name == "Worn");
        game.World.FindPlayer(1).Should().BeNull("the character left the world");
        store.Saved.Should().ContainSingle().Which.Should().Be(new CharacterState(1, 1000, 2000, -100, CurrentHp: 90, CurrentMp: 40, CurrentCp: 60, MaxHp: 151, MaxMp: 73, MaxCp: 90));
        game.Link.InGame.Should().Equal(["alice"], because: "the login half still holds the account as in game");
        game.Link.Logouts.Should().BeEmpty();
    }

    [Fact]
    public async Task A_character_that_returned_to_the_selection_can_be_selected_and_enter_the_world_again()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn"));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);
        await client.SendAsync(CharacterPackets.RequestRestart());
        CharacterPackets.ReadRestartResponse(await client.ReceiveAsync());
        CharacterPackets.ReadCharacterList(await client.ReceiveAsync());

        var (info, _) = await EnterAsync(client, slot: 0);

        info.Name.Should().Be("Worn");
        game.World.FindPlayer(1).Should().NotBeNull("the character is in the world again");
    }

    [Fact]
    public async Task A_restart_request_before_the_character_enters_the_world_is_ignored()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn"));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.RequestRestart());

        await ExpectNothingAsync(client);
        game.Link.Logouts.Should().BeEmpty("the account is still held");
    }

    [Fact]
    public async Task A_logout_from_the_world_answers_leave_world_closes_the_connection_saves_the_character_and_logs_the_account_out()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn") with { X = 1000, Y = 2000, Z = -100 });
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(CharacterPackets.Logout());

        CharacterPackets.ReadLeaveWorld(await client.ReceiveAsync());
        (await client.TryReceiveAsync()).Should().BeNull("the server closes the connection after the reply");
        await Wait.UntilAsync(() => game.World.FindPlayer(1) is null && store.Saved.Count == 1, "the character to leave the world and be saved");
        game.Link.Logouts.Should().Equal(["alice"], because: "the account is released with the connection");
        game.Link.InGame.Should().BeEmpty();
    }

    [Fact]
    public async Task A_logout_before_the_character_enters_the_world_is_ignored()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn"));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.Logout());

        await ExpectNothingAsync(client);
        game.Link.Logouts.Should().BeEmpty("the account is still held");
    }

    [Fact]
    public async Task A_kick_for_an_account_in_the_world_disconnects_it_saves_its_character_and_logs_it_out()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn") with { X = 1000, Y = 2000, Z = -100 });
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        game.Link.Kick("alice");

        (await client.TryReceiveAsync()).Should().BeNull("the server closes the connection");
        await Wait.UntilAsync(() => game.World.FindPlayer(1) is null && store.Saved.Count == 1, "the kicked character to leave the world and be saved");
        store.Saved.Single().Should().Be(new CharacterState(1, 1000, 2000, -100, CurrentHp: 90, CurrentMp: 40, CurrentCp: 60, MaxHp: 151, MaxMp: 73, MaxCp: 90));
        game.Link.Logouts.Should().Equal(["alice"], because: "the logout is sent once, by the kick");
        game.Link.InGame.Should().BeEmpty();
    }

    [Fact]
    public async Task After_a_kick_the_account_can_play_again()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn"));
        await using var game = GameStack.Start(characters: store);
        await using var first = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, first, "alice");
        game.Link.Kick("alice");
        (await first.TryReceiveAsync()).Should().BeNull("the server closes the first connection");

        await using var second = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await second.SendAsync(GamePackets.ProtocolVersion(273));
        GamePackets.ReadKeyReply(await second.ReceiveAsync());
        await second.SendAsync(GamePackets.AuthLogin("alice", 1, 2, 3, 4));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 2, "the second play check to reach the login half");
        game.Link.Respond("alice", accepted: true);

        CharacterPackets.ReadCharacterList(await second.ReceiveAsync()).Characters.Should().ContainSingle(character => character.Name == "Worn");
        game.Link.InGame.Should().Equal("alice");
    }

    [Fact]
    public async Task A_kick_for_an_account_waiting_for_the_play_check_disconnects_it_and_a_late_answer_is_ignored()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn"));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        GamePackets.ReadKeyReply(await client.ReceiveAsync());
        await client.SendAsync(GamePackets.AuthLogin("alice", 1, 2, 3, 4));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the play check to reach the login half");

        game.Link.Kick("alice");

        (await client.TryReceiveAsync()).Should().BeNull("the server closes the connection");
        game.Link.Respond("alice", accepted: true);
        game.Link.InGame.Should().BeEmpty("the late answer for a kicked account is ignored");
        game.Link.Logouts.Should().Equal("alice");
    }

    [Fact]
    public async Task A_kick_for_an_account_this_server_does_not_hold_still_sends_the_logout_as_the_reference_does()
    {
        await using var game = GameStack.Start();

        game.Link.Kick("bob");

        game.Link.Logouts.Should().Equal("bob");
    }
}
