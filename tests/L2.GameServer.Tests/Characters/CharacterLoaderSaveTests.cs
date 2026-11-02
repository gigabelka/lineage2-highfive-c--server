using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Characters;

/// <summary>
/// What a character writes back when it leaves the world: its place and vitals, and the level, experience, skill points, access level and item enchant
/// level the administrative commands can change.
/// </summary>
public sealed class CharacterLoaderSaveTests
{
    [Fact]
    public void Saving_a_character_writes_its_level_experience_skill_points_and_access_level()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Admin", account: "account");
        var store = new RecordingCharacterStore(record);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var player = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([], WorldFixture.NextObjectId));
        player.SetLevel(2);
        player.Exp = 68;
        player.Sp = 7;
        player.AccessLevel = 100;

        loader.Save(player);

        var saved = store.Saved.Should().ContainSingle().Which;
        saved.Level.Should().Be(2);
        saved.Exp.Should().Be(68);
        saved.Sp.Should().Be(7);
        saved.AccessLevel.Should().Be(100);
    }

    [Fact]
    public void Saving_a_character_writes_the_enchant_level_of_an_item()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Admin", account: "account");
        var store = new RecordingCharacterStore(record);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var sword = new ItemInstance(
            9001,
            TestDatapack.Shared.Items.Find(2369)!,
            1,
            12,
            ItemLocation.Inventory,
            0);
        var player = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([sword]));

        loader.Save(player);

        store.ListItems(record.ObjectId).Should().ContainSingle().Which.EnchantLevel.Should().Be(12);
    }

    [Fact]
    public void Loading_a_character_gives_it_the_warehouse_and_the_freight_the_store_holds()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Keeper", account: "account");
        var store = new RecordingCharacterStore(record)
            .WithContainerItems(record.ObjectId, ItemLocation.Warehouse, new StoredItem(7001, 2369, 1, 3, ItemLocation.Warehouse, 0))
            .WithContainerItems(record.ObjectId, ItemLocation.Freight, new StoredItem(7002, 2369, 2, 0, ItemLocation.Freight, 0));
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);

        var player = loader.Load(record);

        player.Warehouse.Items.Should().ContainSingle().Which.ObjectId.Should().Be(7001);
        player.Warehouse.Items[0].Location.Should().Be(ItemLocation.Warehouse);
        player.Warehouse.Items[0].EnchantLevel.Should().Be(3);
        player.Freight.Items.Should().ContainSingle().Which.Count.Should().Be(2);
    }

    [Fact]
    public void Saving_a_character_writes_its_warehouse_and_freight()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Keeper", account: "account");
        var store = new RecordingCharacterStore(record);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var player = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));
        player.Warehouse.AddItem(TestDatapack.Shared.Items.Find(2369)!, 1);
        player.Freight.AddItem(TestDatapack.Shared.Items.Find(2369)!, 2);

        loader.Save(player);

        store.StoredContainer(record.ObjectId, ItemLocation.Warehouse).Should().ContainSingle()
            .Which.Location.Should().Be(ItemLocation.Warehouse);
        store.StoredContainer(record.ObjectId, ItemLocation.Freight).Should().ContainSingle()
            .Which.Count.Should().Be(2);
    }

    [Fact]
    public void A_character_is_loaded_with_its_items_elemental_attributes()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Keeper", account: "account");
        var store = new RecordingCharacterStore(record)
            .WithItems(record.ObjectId, new StoredItem(7001, 2369, 1, 0, ItemLocation.Inventory, 0, [new StoredElement(0, 20)]));
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);

        var player = loader.Load(record);

        player.Inventory.Items.Should().ContainSingle().Which.GetElemental(0)!.Value.Should().Be(20, "the fire attribute comes back with the item");
    }

    [Fact]
    public void Saving_a_character_writes_its_items_elemental_attributes()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Keeper", account: "account");
        var store = new RecordingCharacterStore(record);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var sword = new ItemInstance(9001, TestDatapack.Shared.Items.Find(2369)!, 1, 0, ItemLocation.Inventory, 0);
        sword.SetElement(0, 20);
        var player = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([sword]));

        loader.Save(player);

        store.ListItems(record.ObjectId).Should().ContainSingle().Which.Elements.Should().Equal(new StoredElement(0, 20));
    }

    [Fact]
    public void A_character_is_loaded_with_the_item_reuse_still_running()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Counter", account: "account");
        var end = fixture.Time.GetUtcNow().ToUnixTimeMilliseconds() + 1500;
        var store = new RecordingCharacterStore(record)
            .WithItems(record.ObjectId, new StoredItem(7001, 4393, 1, 0, ItemLocation.Inventory, 0))
            .WithItemReuse(record.ObjectId, new StoredItemReuse(4393, 7001, 1500, end));
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);

        var player = loader.Load(record);

        player.ItemRemainingReuseMs(7001).Should().Be(1500, "the delay the character left the world with goes on");
    }

    [Fact]
    public void A_reuse_row_of_an_item_without_a_delay_is_dropped()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Counter", account: "account");
        var end = fixture.Time.GetUtcNow().ToUnixTimeMilliseconds() + 1500;
        var store = new RecordingCharacterStore(record)
            .WithItems(record.ObjectId, new StoredItem(7001, 2369, 1, 0, ItemLocation.Inventory, 0))
            .WithItemReuse(record.ObjectId, new StoredItemReuse(2369, 7001, 1500, end));
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);

        var player = loader.Load(record);

        player.ItemRemainingReuseMs(7001).Should().Be(-1, "the item itself has no reuse delay");
    }

    [Fact]
    public void Saving_a_character_writes_the_item_reuse_still_running()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Counter", account: "account");
        var store = new RecordingCharacterStore(record);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var item = new ItemInstance(9001, TestDatapack.Shared.Items.Find(4393)!, 1, 0, ItemLocation.Inventory, 0);
        var player = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([item]));
        player.AddItemTimeStamp(item, 1500);

        loader.Save(player);

        var saved = store.ItemReuseOf(record.ObjectId).Should().ContainSingle().Which;
        saved.ItemId.Should().Be(4393);
        saved.ItemObjectId.Should().Be(9001);
        saved.ReuseDelay.Should().Be(1500);
        saved.SystemTime.Should().Be(fixture.Time.GetUtcNow().ToUnixTimeMilliseconds() + 1500);
    }
}
