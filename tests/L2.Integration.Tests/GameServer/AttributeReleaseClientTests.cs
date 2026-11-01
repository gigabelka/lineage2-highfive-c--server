using FluentAssertions;
using L2.GameServer.Administration;
using L2.GameServer.Handlers;
using L2.GameServer.Items;
using L2.GameServer.Stats;
using L2.Integration.Tests.GameServer.Support;
using Microsoft.Extensions.Logging.Abstractions;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The release of an elemental attribute over loopback sockets: the administrative command opens the window with the price of each item, and the client's
/// own request takes the attribute off and charges the price. The sandbox has no merchant with the reference's release bypass, so <c>//releaseattribute</c>
/// opens the window.
/// </summary>
public sealed class AttributeReleaseClientTests
{
    private const int Owner = 1;
    private const int Sword = 9001;
    private const int SwordItemId = 52; // Vesper Dual Sword: S84, a weapon
    private const int Adena = 9002;
    private const long Price = 200_000;

    [Fact]
    public async Task The_window_prices_the_attribute_and_the_request_takes_it_off()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(Owner, "Owner", accessLevel: 100))
            .WithItems(
                Owner,
                new StoredItem(Sword, SwordItemId, 1, 0, ItemLocation.Inventory, 0, [new StoredElement(Elements.Fire, 20)]),
                new StoredItem(Adena, 57, 300_000, 0, ItemLocation.Inventory, 1));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(GamePackets.SendBypassBuildCmd("releaseattribute"));
        var entries = FreightPackets.ReadAttributeCancelWindow(await client.ReceiveAsync());
        entries.Should().ContainSingle().Which.Should().Be(new FreightPackets.ReleaseEntry(Sword, Price));

        await client.SendAsync(FreightPackets.ReleaseAttribute(Sword, Elements.Fire));
        await client.ReceiveAsync(); // the character's info
        var changes = ItemPackets.ReadInventoryUpdate(await client.ReceiveAsync());
        changes.Should().ContainSingle().Which.Kind.Should().Be((short)ItemUpdateKind.Modified);
        await client.ReceiveAsync(); // the message page
        var (result, objectId, element) = FreightPackets.ReadAttributeCancelResult(await client.ReceiveAsync());

        result.Should().Be(1);
        objectId.Should().Be(Sword);
        element.Should().Be(Elements.Fire);
        var player = game.World.FindPlayer(Owner)!;
        player.Inventory.Items[0].Elementals.Should().BeEmpty();
        player.Adena.Should().Be(300_000 - Price);
    }

    [Fact]
    public async Task An_item_without_the_attribute_is_not_released()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(Owner, "Owner", accessLevel: 100))
            .WithItems(
                Owner,
                new StoredItem(Sword, SwordItemId, 1, 0, ItemLocation.Inventory, 0, [new StoredElement(Elements.Fire, 20)]),
                new StoredItem(Adena, 57, 300_000, 0, ItemLocation.Inventory, 1));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(FreightPackets.ReleaseAttribute(Sword, Elements.Water));

        await ExpectNothingAsync(client);
        game.World.FindPlayer(Owner)!.Adena.Should().Be(300_000);
    }

    [Fact]
    public async Task An_attribute_that_cannot_be_paid_for_stays()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(Owner, "Owner", accessLevel: 100))
            .WithItems(
                Owner,
                new StoredItem(Sword, SwordItemId, 1, 0, ItemLocation.Inventory, 0, [new StoredElement(Elements.Fire, 20)]),
                new StoredItem(Adena, 57, 1_000, 0, ItemLocation.Inventory, 1));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(FreightPackets.ReleaseAttribute(Sword, Elements.Fire));
        await client.ReceiveAsync(); // the message page

        await ExpectNothingAsync(client);
        var player = game.World.FindPlayer(Owner)!;
        player.Inventory.Items[0].Elementals.Should().ContainSingle();
        player.Adena.Should().Be(1_000);
    }

    private static AdminCommandHandler Dispatcher()
    {
        var data = new AdminData(
        [
            Level(0),
            Level(100, isGm: true),
        ],
        [new AdminCommandRight("admin_releaseattribute", "Opens the attribute release window.", 100, false)]);
        var registries = HandlerRegistries.CreateEmpty();
        registries.Admin.Register(new AdminReleaseElement());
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
}
