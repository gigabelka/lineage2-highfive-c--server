using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The warehouse, the freight and the refund: where a transferred item goes, how a stack joins another, the capacity of each container, the refund's
/// twelve-item rule, and the rules of the datapack that say what may be deposited.
/// </summary>
public sealed class WarehouseTests
{
    private static readonly ItemTemplate Sword = new(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Weight: 100);
    private static readonly ItemTemplate Arrow = new(17, "Arrow", ItemKind.EtcItem, BodyPart.None, Weight: 1, Stackable: true);

    /// <summary>A character whose inventory and store containers can create items, as the test's world gives them object ids.</summary>
    private static Player CreatePlayer(WorldFixture fixture, string name) =>
        new(
            fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), name, account: "account"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory([], WorldFixture.NextObjectId));

    [Fact]
    public void A_whole_item_moves_with_its_object_id_and_its_enchant_level()
    {
        var fixture = WorldFixture.Create();
        var player = CreatePlayer(fixture, "Keeper");
        player.Inventory.AddItem(Sword, 1);
        var sword = player.Inventory.Items[0];
        sword.EnchantLevel = 7;

        var moved = player.Inventory.TransferItem(sword, 1, player.Warehouse);

        moved.Should().BeSameAs(sword);
        player.Warehouse.Items.Should().ContainSingle().Which.Should().BeSameAs(sword);
        sword.Location.Should().Be(ItemLocation.Warehouse);
        sword.EnchantLevel.Should().Be(7);
        player.Inventory.Items.Should().BeEmpty();
    }

    [Fact]
    public void An_item_the_container_creates_takes_the_warehouse_location()
    {
        var fixture = WorldFixture.Create();
        var player = CreatePlayer(fixture, "Keeper");

        var stored = player.Warehouse.AddItem(Sword, 1);

        stored.Location.Should().Be(ItemLocation.Warehouse);
        stored.Slot.Should().Be(0);
    }

    [Fact]
    public void A_stackable_item_joins_the_stack_of_its_id_in_the_warehouse()
    {
        var fixture = WorldFixture.Create();
        var player = CreatePlayer(fixture, "Keeper");
        player.Warehouse.AddItem(Arrow, 100);
        player.Inventory.AddItem(Arrow, 10);

        player.Inventory.TransferItem(player.Inventory.Items[0], 10, player.Warehouse);

        player.Warehouse.Items.Should().ContainSingle();
        player.Warehouse.GetItemCount(Arrow.Id).Should().Be(110);
        player.Inventory.Items.Should().BeEmpty();
    }

    [Fact]
    public void A_count_split_off_a_stack_takes_a_new_object_id()
    {
        var fixture = WorldFixture.Create();
        var player = CreatePlayer(fixture, "Keeper");
        player.Inventory.AddItem(Arrow, 10);
        var arrows = player.Inventory.Items[0];

        var moved = player.Inventory.TransferItem(arrows, 4, player.Warehouse);

        moved.Should().NotBeNull();
        moved!.ObjectId.Should().NotBe(arrows.ObjectId);
        moved.Count.Should().Be(4);
        arrows.Count.Should().Be(6);
        moved.Location.Should().Be(ItemLocation.Warehouse);
    }

    [Fact]
    public void A_worn_item_is_not_transferred()
    {
        var fixture = WorldFixture.Create();
        var player = CreatePlayer(fixture, "Keeper");
        var sword = player.Inventory.AddItem(Sword, 1);
        player.Inventory.Equip(sword).Should().BeTrue();

        player.Inventory.TransferItem(sword, 1, player.Warehouse).Should().BeNull();
        player.Warehouse.Items.Should().BeEmpty();
    }

    [Fact]
    public void The_warehouse_has_the_places_of_the_race_plus_its_limit_statistic()
    {
        var fixture = WorldFixture.Create();
        var player = CreatePlayer(fixture, "Keeper");

        player.WarehouseLimit.Should().Be(100, "a Human has the shipped hundred places and no whLimit statistic");
        player.Warehouse.ValidateCapacity(player.Warehouse.Limit).Should().BeTrue();
        player.Warehouse.ValidateCapacity(player.Warehouse.Limit + 1).Should().BeFalse();
    }

    [Fact]
    public void A_dwarf_has_the_shipped_dwarven_places()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Dwarf", account: "account") with { Race = Race.Dwarf };
        var player = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));

        player.WarehouseLimit.Should().Be(120);
    }

    [Fact]
    public void The_refund_drops_the_oldest_item_beyond_twelve()
    {
        var fixture = WorldFixture.Create();
        var player = CreatePlayer(fixture, "Buyer");

        var items = Enumerable.Range(0, PlayerRefund.MaximumItems + 1)
            .Select(index => player.Refund.AddItem(new ItemTemplate(3000 + index, $"Item {index}", ItemKind.EtcItem, BodyPart.None), 1))
            .ToList();

        player.Refund.Items.Should().HaveCount(PlayerRefund.MaximumItems);
        player.Refund.Items.Should().NotContain(items[0]);
        player.Refund.Items.Should().Contain(items[^1]);
    }

    [Fact]
    public void A_freight_needs_a_tradable_item_and_a_private_warehouse_does_not()
    {
        var untradable = new ItemTemplate(4000, "Bound", ItemKind.EtcItem, BodyPart.None, Tradable: false);

        untradable.CanBeDeposited(privateWarehouse: true).Should().BeTrue();
        untradable.CanBeDeposited(privateWarehouse: false).Should().BeFalse();
        new ItemTemplate(4001, "Undepositable", ItemKind.EtcItem, BodyPart.None, Depositable: false)
            .CanBeDeposited(privateWarehouse: true).Should().BeFalse();
    }
}
