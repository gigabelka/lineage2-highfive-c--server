using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Administration;
using L2.GameServer.Handlers;
using L2.Integration.Tests.GameServer.Support;
using Microsoft.Extensions.Logging.Abstractions;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The two client paths of an administrative command over loopback sockets: the text after <c>//</c>, which the client sends as <c>SendBypassBuildCmd</c>,
/// and a link of an HTML page, which it sends as <c>RequestBypassToServer</c>. The reply is the <c>NpcHtmlMessage</c> the handler sends through the
/// character's notifier. A character that is not a game master is answered with nothing.
/// </summary>
public sealed class AdminCommandTests
{
    [Fact]
    public async Task A_gm_command_typed_after_two_slashes_opens_its_page()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Gm", accessLevel: 100));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(GamePackets.SendBypassBuildCmd("fake"));

        var page = GamePackets.ReadNpcHtml(await client.ReceiveAsync());
        page.Html.Should().Contain("admin ok");
    }

    [Fact]
    public async Task A_gm_link_of_an_html_page_opens_its_page()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Gm", accessLevel: 100));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(GamePackets.RequestBypassToServer("admin_fake"));

        var page = GamePackets.ReadNpcHtml(await client.ReceiveAsync());
        page.Html.Should().Contain("admin ok");
    }

    [Fact]
    public async Task A_character_that_is_not_a_game_master_is_answered_with_nothing()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "User", accessLevel: 0));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(GamePackets.SendBypassBuildCmd("fake"));

        await ExpectNothingAsync(client);
    }

    private static AdminCommandHandler Dispatcher()
    {
        var data = new AdminData(
        [
            Level(0),
            Level(100, isGm: true),
        ],
        [new AdminCommandRight("admin_fake", "A fake command.", 100, false)]);
        var registries = HandlerRegistries.CreateEmpty();
        registries.Admin.Register(new PageHandler());
        return new AdminCommandHandler(data, registries, NullLogger<AdminCommandHandler>.Instance);
    }

    private static AccessLevel Level(int level, bool isGm = false) => new(
        level,
        "Level",
        NameColor: 0xFFFFFF,
        TitleColor: 0xFFFFFF,
        ChildAccess: 0,
        isGm,
        AllowPeaceAttack: false,
        AllowFixedRes: false,
        AllowTransaction: true,
        AllowAltG: false,
        GiveDamage: true,
        TakeAggro: true,
        GainExp: true);

    private sealed class PageHandler : IAdminCommandHandler
    {
        public IReadOnlyList<string> Keys { get; } = ["admin_fake"];

        public bool OnCommand(string command, Player player)
        {
            player.Notifier?.SendHtml("<html><body>admin ok</body></html>");
            return true;
        }
    }
}
