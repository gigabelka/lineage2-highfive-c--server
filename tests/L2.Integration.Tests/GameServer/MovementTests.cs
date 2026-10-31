using FluentAssertions;
using L2.GameServer.Characters;
using L2.Integration.Tests.GameServer.Support;
using L2.Integration.Tests.LoginServer.Support;
using Xunit;
using static L2.Integration.Tests.GameServer.Support.GameSession;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The walk over loopback sockets: a move request starts a walk, a request for the point the character stands on stops it, and the place the client
/// reports is accepted, taken, or answered with the place the server has. The movement task does not run in these tests, so a walk shows as moving,
/// not as arrived. The arrival is tested in the movement tests of the unit project.
/// </summary>
public sealed class MovementTests
{
    private static CharacterRecord StandingCharacter() => CharacterRows.Create(1, "Walker") with { X = 1000, Y = 2000, Z = -100 };

    [Fact]
    public async Task A_move_request_starts_a_walk_and_a_request_for_the_point_the_character_stands_on_stops_it()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(StandingCharacter()));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(WorldPackets.MoveToLocation(1100, 2000, -100, 1000, 2000, -100, mode: 1));
        await Wait.UntilAsync(() => game.World.FindPlayer(1)!.IsMoving, "the walk to start");

        await client.SendAsync(WorldPackets.MoveToLocation(1000, 2000, -100, 1000, 2000, -100, mode: 1));
        await Wait.UntilAsync(() => !game.World.FindPlayer(1)!.IsMoving, "the walk to stop where the character stands");
    }

    [Fact]
    public async Task A_dead_character_does_not_walk()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(StandingCharacter()));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);
        game.World.FindPlayer(1)!.Die();
        await ReadDieAsync(client);

        await client.SendAsync(WorldPackets.MoveToLocation(1100, 2000, -100, 1000, 2000, -100, mode: 1));

        await ExpectNothingAsync(client);
        game.World.FindPlayer(1)!.IsMoving.Should().BeFalse("the character is dead");
    }

    [Fact]
    public async Task A_reported_place_close_to_the_servers_place_is_accepted_without_a_reply()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(StandingCharacter()));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(WorldPackets.ValidatePosition(1010, 2005, -100, 0));

        await ExpectNothingAsync(client);
        var player = game.World.FindPlayer(1)!;
        (player.X, player.Y).Should().Be((1000, 2000), "a small gap is not followed");
    }

    [Fact]
    public async Task A_reported_place_far_enough_to_be_corrected_is_taken_and_the_client_is_sent_the_place_the_server_now_has()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(StandingCharacter()));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(WorldPackets.ValidatePosition(1400, 2400, -100, 0));

        WorldPackets.ReadValidateLocation(await client.ReceiveAsync()).Should().Be((1, 1400, 2400, -100, 0));
        var player = game.World.FindPlayer(1)!;
        (player.X, player.Y, player.Z).Should().Be((1400, 2400, -100), "the server takes the client's place, which the client is then told");
    }

    [Fact]
    public async Task A_reported_place_too_far_to_be_corrected_is_taken_without_a_reply()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(StandingCharacter()));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(WorldPackets.ValidatePosition(1700, 2000, -100, 0));

        await ExpectNothingAsync(client);
        game.World.FindPlayer(1)!.X.Should().Be(1700, "the reference does not compare a gap of 600 units or more, and follows the client");
    }

    [Fact]
    public async Task A_reported_place_outside_the_map_is_answered_with_the_place_the_server_has()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(StandingCharacter()));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(WorldPackets.ValidatePosition(300_000, 2000, -100, 0));

        WorldPackets.ReadTeleportToLocation(await client.ReceiveAsync()).Should().Be((1, 1000, 2000, -100, 0));
        game.World.FindPlayer(1)!.X.Should().Be(1000, "the character stays where the server has it");
    }

    [Fact]
    public async Task A_reported_height_out_of_range_is_answered_with_the_place_the_server_has()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(StandingCharacter()));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(WorldPackets.ValidatePosition(1000, 2000, 25_000, 0));

        WorldPackets.ReadTeleportToLocation(await client.ReceiveAsync()).Should().Be((1, 1000, 2000, -100, 0));
    }
}
