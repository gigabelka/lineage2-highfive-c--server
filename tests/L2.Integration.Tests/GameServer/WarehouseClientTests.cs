using FluentAssertions;
using L2.GameServer.Administration;
using L2.GameServer.Handlers;
using L2.GameServer.Items;
using L2.Integration.Tests.GameServer.Support;
using Microsoft.Extensions.Logging.Abstractions;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The warehouse over loopback sockets: the administrative command opens the deposit window, the client's deposit packet moves the item out of the
/// inventory, and the withdrawal window and packet bring it back with its object id and its enchant level. The sandbox has no warehouse keeper NPC, so the
/// window is opened by <c>//warehouse</c>; the client's own packets are the reference's.
/// </summary>
public sealed class WarehouseClientTests
{
    private const int Sword = 7001;
    private const int SwordItemId = 2369;

    [Fact]
    public async Task An_item_deposited_into_the_warehouse_can_be_withdrawn_again()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Keeper", accessLevel: 100))
            .WithItems(1, new StoredItem(Sword, SwordItemId, 1, 4, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(GamePackets.SendBypassBuildCmd("warehouse deposit"));
        var (depositType, _, deposited) = ItemPackets.ReadWarehouseList(await client.ReceiveAsync(), deposit: true);
        depositType.Should().Be(WarehouseWindowTypes.Private);
        deposited.Should().ContainSingle().Which.ObjectId.Should().Be(Sword);

        await client.SendAsync(ItemPackets.DepositToWarehouse((Sword, 1)));
        var depositChanges = ItemPackets.ReadInventoryUpdate(await client.ReceiveAsync());
        depositChanges.Should().ContainSingle().Which.Kind.Should().Be((short)ItemUpdateKind.Removed);
        await client.ReceiveAsync(); // the character's info
        var player = game.World.FindPlayer(1)!;
        player.Warehouse.Items.Should().ContainSingle().Which.ObjectId.Should().Be(Sword);
        player.Inventory.Items.Should().BeEmpty();

        await client.SendAsync(GamePackets.SendBypassBuildCmd("warehouse withdraw"));
        var (withdrawType, _, withdrawn) = ItemPackets.ReadWarehouseList(await client.ReceiveAsync(), deposit: false);
        withdrawType.Should().Be(WarehouseWindowTypes.Private);
        withdrawn.Should().ContainSingle().Which.ObjectId.Should().Be(Sword);

        await client.SendAsync(ItemPackets.WithdrawFromWarehouse((Sword, 1)));
        var withdrawChanges = ItemPackets.ReadInventoryUpdate(await client.ReceiveAsync());
        withdrawChanges.Should().ContainSingle().Which.Kind.Should().Be((short)ItemUpdateKind.New);
        await client.ReceiveAsync(); // the character's info

        player.Warehouse.Items.Should().BeEmpty();
        player.Inventory.Items.Should().ContainSingle().Which.ObjectId.Should().Be(Sword);
        player.Inventory.Items[0].EnchantLevel.Should().Be(4, "the item kept the level the store gave it");
    }

    [Fact]
    public async Task A_deposit_without_an_open_window_does_nothing()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Keeper", accessLevel: 100))
            .WithItems(1, new StoredItem(Sword, SwordItemId, 1, 0, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store, admin: Dispatcher());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(ItemPackets.DepositToWarehouse((Sword, 1)));

        await ExpectNothingAsync(client);
        game.World.FindPlayer(1)!.Inventory.Items.Should().ContainSingle();
    }

    private static AdminCommandHandler Dispatcher()
    {
        var data = new AdminData(
        [
            Level(0),
            Level(100, isGm: true),
        ],
        [new AdminCommandRight("admin_warehouse", "Opens a storage window.", 100, false)]);
        var registries = HandlerRegistries.CreateEmpty();
        registries.Admin.Register(new AdminWarehouse());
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
