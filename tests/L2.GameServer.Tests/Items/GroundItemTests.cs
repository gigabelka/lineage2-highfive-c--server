using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Actors;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The items a monster drops and a character picks up: the death drop laid on the ground or put straight into the killer's inventory, the pickup by a
/// click, the removal of an item when its time has passed, and the settings that decide it all.
/// </summary>
public sealed class GroundItemTests
{
    private const int GiranX = 82512;
    private const int GiranY = 148649;
    private const int GiranZ = -3495;
    private const int Adena = 57;
    private const int Sword = 2369;

    [Fact]
    public void A_monster_killed_by_a_character_lays_its_drop_on_the_ground_near_the_corpse()
    {
        var fixture = Fixture(dropsEnabled: true);
        var killer = SpawnedPlayer(fixture, "Killer");
        var monster = SpawnedMonster(fixture, drops: [(Adena, 100)], x: GiranX + 100);

        monster.ReduceCurrentHp(monster.MaxHp, killer, null);

        var item = fixture.Registry.Objects.OfType<GroundItem>().Should().ContainSingle().Subject;
        item.ItemId.Should().Be(Adena);
        item.Count.Should().Be(1);
        item.InstanceId.Should().Be(monster.InstanceId);
        item.X.Should().BeInRange(monster.X - 70, monster.X + 70);
        item.Y.Should().BeInRange(monster.Y - 70, monster.Y + 70);
        item.Z.Should().Be(monster.Z + 20);
        killer.Inventory.GetItemCount(Adena).Should().Be(0, "the shipped configuration puts the drop on the ground, not in the inventory");
    }

    [Fact]
    public void The_characters_that_see_the_drop_are_shown_it_and_the_monster_that_dropped_it()
    {
        var fixture = Fixture(dropsEnabled: true);
        var killer = SpawnedPlayer(fixture, "Killer");
        var watcher = SpawnedPlayer(fixture, "Watcher");
        var notifier = new RecordingNotifier();
        watcher.Notifier = notifier;
        var monster = SpawnedMonster(fixture, drops: [(Sword, 100)], x: GiranX + 100);

        monster.ReduceCurrentHp(monster.MaxHp, killer, null);

        var item = fixture.Registry.Objects.OfType<GroundItem>().Single();
        notifier.ObjectsSeen.Should().Contain(item);
        item.DropperObjectId.Should().Be(0, "after the spawn the dropper is cleared, so a later character is told SpawnItem");
    }

    [Fact]
    public void With_auto_loot_the_drop_goes_straight_into_the_killer_inventory()
    {
        var fixture = Fixture(dropsEnabled: true, autoLoot: true);
        var killer = SpawnedPlayer(fixture, "Killer");
        var notifier = new RecordingNotifier();
        killer.Notifier = notifier;
        var monster = SpawnedMonster(fixture, drops: [(Sword, 100)], x: GiranX + 100);

        monster.ReduceCurrentHp(monster.MaxHp, killer, null);

        fixture.Registry.Objects.OfType<GroundItem>().Should().BeEmpty();
        killer.Inventory.GetItemCount(Sword).Should().Be(1);
        notifier.ItemChanges.Should().ContainSingle().Which.Should().ContainSingle()
            .Which.Kind.Should().Be(ItemUpdateKind.New);
    }

    [Fact]
    public void Disabled_drops_leave_nothing_behind()
    {
        var fixture = Fixture(dropsEnabled: false);
        var killer = SpawnedPlayer(fixture, "Killer");
        var monster = SpawnedMonster(fixture, drops: [(Adena, 100)]);

        monster.ReduceCurrentHp(monster.MaxHp, killer, null);

        fixture.Registry.Objects.OfType<GroundItem>().Should().BeEmpty();
        killer.Inventory.GetItemCount(Adena).Should().Be(0);
    }

    [Fact]
    public void A_monster_killed_by_no_character_drops_nothing()
    {
        var fixture = Fixture(dropsEnabled: true);
        var monster = SpawnedMonster(fixture, drops: [(Adena, 100)]);

        monster.Die();

        fixture.Registry.Objects.OfType<GroundItem>().Should().BeEmpty();
    }

    [Fact]
    public void A_character_picks_an_item_up_and_the_item_leaves_the_world()
    {
        var fixture = Fixture(dropsEnabled: true);
        var player = SpawnedPlayer(fixture, "Picker");
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;
        var item = SpawnedGroundItem(fixture, Adena, count: 5, x: GiranX + 20);

        player.PickUp(item).Should().BeTrue();

        player.Inventory.GetItemCount(Adena).Should().Be(5);
        item.IsSpawned.Should().BeFalse();
        notifier.ItemsPicked.Should().ContainSingle().Which.Should().Be((item, player.ObjectId));
        notifier.ObjectsForgotten.Should().Contain(item);
    }

    [Fact]
    public void A_click_on_a_ground_item_walks_the_character_to_it_and_takes_it()
    {
        var fixture = Fixture(dropsEnabled: true);
        var player = SpawnedPlayer(fixture, "Walker");
        var item = SpawnedGroundItem(fixture, Adena, count: 1, x: GiranX + 500);

        player.Click(item, shift: false);

        player.Ai.Intention.Should().Be(L2.GameServer.AI.Intention.PickUp);
        player.Inventory.GetItemCount(Adena).Should().Be(0, "the character walks to the item first");

        for (var i = 0; i < 300 && item.IsSpawned; i++)
        {
            player.Ai.Think();
            fixture.Step();
        }

        item.IsSpawned.Should().BeFalse();
        player.Inventory.GetItemCount(Adena).Should().Be(1);
        player.Ai.Intention.Should().Be(L2.GameServer.AI.Intention.Idle);
    }

    [Fact]
    public void An_item_on_the_ground_is_removed_when_its_time_has_passed()
    {
        var fixture = Fixture(dropsEnabled: true, autoDestroySeconds: 1);
        var item = SpawnedGroundItem(fixture, Adena, count: 1);
        item.DestroyTick.Should().NotBeNull();

        fixture.RunSeconds(1);

        item.IsSpawned.Should().BeFalse();
    }

    [Fact]
    public void With_no_auto_destroy_time_the_item_stays()
    {
        var fixture = Fixture(dropsEnabled: true, autoDestroySeconds: 0);
        var item = SpawnedGroundItem(fixture, Adena, count: 1);

        fixture.RunSeconds(3);

        item.IsSpawned.Should().BeTrue();
        item.DestroyTick.Should().BeNull();
    }

    [Fact]
    public void A_dead_character_picks_nothing_up()
    {
        var fixture = Fixture(dropsEnabled: true);
        var player = SpawnedPlayer(fixture, "Dead");
        var item = SpawnedGroundItem(fixture, Adena, count: 1);
        player.Die();

        player.PickUp(item).Should().BeFalse();

        item.IsSpawned.Should().BeTrue();
        player.Inventory.GetItemCount(Adena).Should().Be(0);
    }

    [Fact]
    public void The_item_settings_read_the_reference_keys()
    {
        var rates = IniConfigReader.Parse("""
            RateExtractable = 3
            DisableMonsterDrops = False
            """);
        var player = IniConfigReader.Parse("""
            FreightPrice = 500
            MaximumFreightSlots = 50
            AutoLoot = True
            AutoLootRaids = True
            AutoLootHerbs = True
            """);
        var general = IniConfigReader.Parse("""
            AutoDestroyDroppedItemAfter = 120
            MultipleItemDrop = False
            """);

        var settings = ItemSettings.From(rates, player, general);

        settings.RateExtractable.Should().Be(3);
        settings.DisableMonsterDrops.Should().BeFalse();
        settings.FreightPrice.Should().Be(500);
        settings.FreightSlots.Should().Be(50);
        settings.AutoLoot.Should().BeTrue();
        settings.AutoLootRaids.Should().BeTrue();
        settings.AutoLootHerbs.Should().BeTrue();
        settings.AutoDestroyItemAfterSeconds.Should().Be(120);
        settings.MultipleItemDrop.Should().BeFalse();
    }

    [Fact]
    public void The_shipped_defaults_are_the_reference_defaults()
    {
        var settings = ItemSettings.From(IniConfigReader.Parse(string.Empty));

        settings.DisableMonsterDrops.Should().BeFalse();
        settings.AutoLoot.Should().BeFalse();
        settings.AutoDestroyItemAfterSeconds.Should().Be(600);
        settings.MultipleItemDrop.Should().BeTrue();
    }

    private static WorldFixture Fixture(bool dropsEnabled, bool autoLoot = false, int autoDestroySeconds = 600) =>
        WorldFixture.Create(
            items: TestDatapack.Shared.Items,
            itemSettings: new ItemSettings(
                RateExtractable: 1,
                DisableMonsterDrops: !dropsEnabled,
                AutoLoot: autoLoot,
                AutoDestroyItemAfterSeconds: autoDestroySeconds));

    private static Player SpawnedPlayer(WorldFixture fixture, string name)
    {
        var player = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), name);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        return player;
    }

    private static Monster SpawnedMonster(WorldFixture fixture, (int ItemId, double Chance)[] drops, int x = GiranX + 100)
    {
        var monster = new Monster(fixture.Registry, WorldFixture.NextObjectId(), "Drop test", NpcFixtures.Mob(20583, drops: drops));
        monster.SpawnMe(x, GiranY, GiranZ);
        return monster;
    }

    private static GroundItem SpawnedGroundItem(WorldFixture fixture, int itemId, long count, int x = GiranX + 20)
    {
        var template = TestDatapack.Shared.Items.Find(itemId);
        template.Should().NotBeNull();
        var item = new GroundItem(fixture.Registry, WorldFixture.NextObjectId(), template!, count, dropperObjectId: 0)
        {
            DestroyTick = fixture.Registry.ItemSettings.AutoDestroyItemAfterSeconds > 0
                ? fixture.Registry.Clock.GameTicks + (fixture.Registry.ItemSettings.AutoDestroyItemAfterSeconds * L2.GameServer.Time.GameTimeTaskManager.TicksPerSecond)
                : null,
        };
        item.SpawnMe(x, GiranY, GiranZ);
        return item;
    }
}
