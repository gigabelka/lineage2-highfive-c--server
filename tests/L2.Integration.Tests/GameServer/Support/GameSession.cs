using FluentAssertions;
using L2.Integration.Tests.LoginServer.Support;
using Xunit;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// The steps every in-world test runs over the socket: the play check, the selection, the enter-world sequence, and the reads that show nothing came.
/// </summary>
internal static class GameSession
{
    /// <summary>How long a test waits for a packet that should not come.</summary>
    public static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400);

    /// <summary>Runs the protocol check and the play request, and reads the character list the server sends after the login half accepts it.</summary>
    public static async Task LogInAsync(GameStack game, GameClientSimulator client, string account)
    {
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        GamePackets.ReadKeyReply(await client.ReceiveAsync());
        await client.SendAsync(GamePackets.AuthLogin(account, 1, 2, 3, 4));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the play check to reach the login half");
        game.Link.Respond(account, accepted: true);
        CharacterPackets.ReadCharacterList(await client.ReceiveAsync());
    }

    /// <summary>Selects the character in a slot. The server answers with the state packet and the selected character.</summary>
    public static async Task SelectAsync(GameClientSimulator client, int slot)
    {
        await client.SendAsync(CharacterPackets.CharacterSelect(slot));
        CharacterPackets.ExpectSsqInfo(await client.ReceiveAsync());
        CharacterPackets.ReadCharacterSelected(await client.ReceiveAsync());
    }

    /// <summary>Selects the character in a slot and enters the world with it. Returns the info and the items the server sends, and reads the hennas' info too.</summary>
    public static async Task<(WorldPackets.UserInfo Info, IReadOnlyList<WorldPackets.ItemEntry> Items)> EnterAsync(GameClientSimulator client, int slot)
    {
        await SelectAsync(client, slot);
        await client.SendAsync(WorldPackets.EnterWorld());
        var info = WorldPackets.ReadUserInfo(await client.ReceiveAsync());
        var items = WorldPackets.ReadItemList(await client.ReceiveAsync(), out _);
        WorldPackets.ReadHennaInfo(await client.ReceiveAsync());
        WorldPackets.ReadSkillList(await client.ReceiveAsync());
        return (info, items);
    }

    /// <summary>Reads the <c>Die</c> packet the server sends when a character dies.</summary>
    public static async Task<(int ObjectId, bool CanTeleport)> ReadDieAsync(GameClientSimulator client) =>
        WorldPackets.ReadDie(await client.ReceiveAsync());

    /// <summary>Fails when the server sends a packet within <see cref="Quiet"/>, and passes when it stays silent.</summary>
    public static async Task ExpectNothingAsync(GameClientSimulator client)
    {
        var exception = await Record.ExceptionAsync(() => client.ReceiveAsync(Quiet));
        exception.Should().BeOfType<TimeoutException>("the server answers nothing");
    }
}
