using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The reuse delay of an item: a used item is disabled for its delay and the items of its shared group with it, the delay passes with the clock, and the
/// stamps that are still running are written as wall-clock times, so that they survive the character leaving the world.
/// </summary>
public sealed class ItemReuseTests
{
    private const int CalculatorItem = 4394;

    [Fact]
    public void A_used_item_is_disabled_for_its_delay()
    {
        var (_, player, item) = PlayerWith();

        player.AddItemTimeStamp(item, 1500);

        player.ItemRemainingReuseMs(item.ObjectId).Should().Be(1500);
        player.ItemRemainingReuseMs(item.ObjectId + 1).Should().Be(-1, "an item with no stamp has no reuse delay");
    }

    [Fact]
    public void The_delay_passes_with_the_game_clock()
    {
        var (fixture, player, item) = PlayerWith();
        player.AddItemTimeStamp(item, 1500);

        for (var tick = 0; tick < 15; tick++)
        {
            fixture.Step();
        }

        player.ItemRemainingReuseMs(item.ObjectId).Should().Be(0, "fifteen ticks of the clock end the delay");
    }

    [Fact]
    public void An_item_disables_the_other_items_of_its_shared_group()
    {
        var (fixture, player, item) = PlayerWith(sharedGroup: 7);
        var other = new ItemInstance(WorldFixture.NextObjectId(), item.Template, 1, 0, ItemLocation.Inventory, 1);

        player.AddItemTimeStamp(item, 1500);

        player.ReuseDelayOnGroupMs(7).Should().Be(1500);
        player.ReuseDelayOnGroupMs(8).Should().Be(-1, "another group is not disabled");

        for (var tick = 0; tick < 15; tick++)
        {
            fixture.Step();
        }

        player.ReuseDelayOnGroupMs(7).Should().Be(-1, "the group is ready again once the delay passes");
        other.ObjectId.Should().NotBe(item.ObjectId);
    }

    [Fact]
    public void A_restored_stamp_keeps_the_time_it_had()
    {
        var (fixture, player, item) = PlayerWith();
        var end = fixture.Time.GetUtcNow().ToUnixTimeMilliseconds() + 1500;

        player.RestoreItemTimeStamp(item, 1500, end);

        player.ItemRemainingReuseMs(item.ObjectId).Should().Be(1500, "the stamp is read from the wall-clock time the store wrote");
    }

    [Fact]
    public void A_stamp_with_ten_milliseconds_or_less_left_is_not_restored()
    {
        var (fixture, player, item) = PlayerWith();
        var end = fixture.Time.GetUtcNow().ToUnixTimeMilliseconds() + 5;

        player.RestoreItemTimeStamp(item, 1500, end);

        player.ItemRemainingReuseMs(item.ObjectId).Should().Be(-1, "the reference drops a stamp that is almost over");
    }

    [Fact]
    public void Saving_hands_the_wall_clock_end_of_a_running_stamp()
    {
        var (fixture, player, item) = PlayerWith(sharedGroup: 7);
        player.AddItemTimeStamp(item, 1500);

        var saved = player.ItemReuseToSave().Should().ContainSingle().Which;

        saved.Stamp.ItemId.Should().Be(CalculatorItem);
        saved.Stamp.ItemObjectId.Should().Be(item.ObjectId);
        saved.Stamp.ReuseMs.Should().Be(1500);
        saved.Stamp.SharedReuseGroup.Should().Be(7);
        (saved.EndSystemTimeMs - fixture.Time.GetUtcNow().ToUnixTimeMilliseconds()).Should().Be(1500);
    }

    [Fact]
    public void A_stamp_that_has_passed_is_not_saved()
    {
        var (fixture, player, item) = PlayerWith();
        player.AddItemTimeStamp(item, 1500);
        for (var tick = 0; tick < 20; tick++)
        {
            fixture.Step();
        }

        player.ItemReuseToSave().Should().BeEmpty();
    }

    private static (WorldFixture Fixture, Player Player, ItemInstance Item) PlayerWith(int sharedGroup = 0)
    {
        var fixture = WorldFixture.Create();
        var template = new ItemTemplate(
            CalculatorItem,
            "Calculator With Reuse",
            ItemKind.EtcItem,
            BodyPart.None,
            Handler: "Calculator",
            ReuseDelayMs: 1500,
            SharedReuseGroup: sharedGroup);
        var item = new ItemInstance(WorldFixture.NextObjectId(), template, 1, 0, ItemLocation.Inventory, 0);
        var player = new Player(
            fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Counter"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory([item], () => WorldFixture.NextObjectId()));
        return (fixture, player, item);
    }
}
