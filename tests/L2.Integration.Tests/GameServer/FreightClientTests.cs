using FluentAssertions;
using L2.GameServer.Administration;
using L2.GameServer.Characters;
using L2.GameServer.Handlers;
using L2.GameServer.Items;
using L2.Integration.Tests.GameServer.Support;
using Microsoft.Extensions.Logging.Abstractions;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The freight package over loopback sockets: the administrative command opens the list of the account's other characters, the client asks for the items it
/// may send, and the package moves them into the recipient's freight with the fee charged. The sandbox has no freight keeper NPC, so <c>//warehouse
/// package</c> opens the list; the client's own packets are the reference's.
/// </summary>
public sealed class FreightClientTests
{
    private const int Sender = 1;
    private const int Receiver = 2;
    private const int Scroll = 9001;
    private const int ScrollItemId = 13016; // My Teleport Scroll: freightable and stackable
    private const int Sword = 9002;
    private const int SwordItemId = 2369; // not freightable
    private const int Adena = 9003;
    private const int FreightPrice = 1000;

    [Fact]
    public async Task A_package_moves_the_item_into_the_recipients_freight_and_charges_the_fee()
    {
        var store = new FakeCharacterStore(
                CharacterRows.Create(Sender, "Sender", account: "alice", accessLevel: 100),
                CharacterRows.Create(Receiver, "Receiver", account: "alice"))
            .WithItems(
                Sender,
                new StoredItem(Scroll, ScrollItemId, 2, 0, ItemLocation.Inventory, 0),
                new StoredItem(Adena, ItemTemplate.AdenaId, 5_000, 0, ItemLocation.Inventory, 1));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher(store));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(GamePackets.SendBypassBuildCmd("warehouse package"));
        var recipients = FreightPackets.ReadPackageToList(await client.ReceiveAsync());
        recipients.Should().ContainSingle().Which.Should().Be((Receiver, "Receiver"), "the sender itself is not a recipient");

        await client.SendAsync(FreightPackets.RequestPackageSendableItemList(Receiver));
        var (recipient, adena, entries) = FreightPackets.ReadPackageSendableList(await client.ReceiveAsync());
        recipient.Should().Be(Receiver);
        adena.Should().Be(5_000);
        entries.Should().ContainSingle().Which.Should().Be(new FreightPackets.PackageEntry(Scroll, ScrollItemId, 2));

        await client.SendAsync(FreightPackets.SendPackage(Receiver, (Scroll, 2)));
        var changes = ItemPackets.ReadInventoryUpdate(await client.ReceiveAsync());
        changes.Should().ContainSingle().Which.Kind.Should().Be((short)ItemUpdateKind.Removed);
        await client.ReceiveAsync(); // the character's info

        var player = game.World.FindPlayer(Sender)!;
        player.Adena.Should().Be(5_000 - FreightPrice, "one place of the freight was paid");
        player.Inventory.Items.Should().ContainSingle("only the Adena is left");

        var freight = store.StoredContainer(Receiver, ItemLocation.Freight)!;
        freight.Should().ContainSingle().Which.Should().Match<StoredItem>(item => item.ItemId == ScrollItemId && item.Count == 2);
    }

    [Fact]
    public async Task An_item_the_datapack_does_not_let_freight_is_refused()
    {
        var store = new FakeCharacterStore(
                CharacterRows.Create(Sender, "Sender", account: "alice", accessLevel: 100),
                CharacterRows.Create(Receiver, "Receiver", account: "alice"))
            .WithItems(
                Sender,
                new StoredItem(Sword, SwordItemId, 1, 0, ItemLocation.Inventory, 0),
                new StoredItem(Adena, ItemTemplate.AdenaId, 5_000, 0, ItemLocation.Inventory, 1));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher(store));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(FreightPackets.RequestPackageSendableItemList(Receiver));
        var (_, _, sendable) = FreightPackets.ReadPackageSendableList(await client.ReceiveAsync());
        sendable.Should().BeEmpty("the sword is not freightable and the Adena is not either");

        await client.SendAsync(FreightPackets.SendPackage(Receiver, (Sword, 1)));

        await ExpectNothingAsync(client);
        game.World.FindPlayer(Sender)!.Adena.Should().Be(5_000, "a refused package charges no fee");
        store.StoredContainer(Receiver, ItemLocation.Freight).Should().BeNull("nothing was written");
    }

    [Fact]
    public async Task A_package_to_a_character_of_another_account_is_refused()
    {
        var store = new FakeCharacterStore(
                CharacterRows.Create(Sender, "Sender", account: "alice", accessLevel: 100),
                CharacterRows.Create(Receiver, "Receiver", account: "bob"))
            .WithItems(Sender, new StoredItem(Scroll, ScrollItemId, 1, 0, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher(store));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(FreightPackets.SendPackage(Receiver, (Scroll, 1)));

        await ExpectNothingAsync(client);
        game.World.FindPlayer(Sender)!.Inventory.Items.Should().ContainSingle();
    }

    private static AdminCommandHandler Dispatcher(ICharacterStore store)
    {
        var data = new AdminData(
        [
            Level(0),
            Level(100, isGm: true),
        ],
        [new AdminCommandRight("admin_warehouse", "Opens a storage window.", 100, false)]);
        var registries = HandlerRegistries.CreateEmpty();
        registries.Admin.Register(new AdminWarehouse(new CharacterList(store, TimeProvider.System, deleteAfterDays: 1)));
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
