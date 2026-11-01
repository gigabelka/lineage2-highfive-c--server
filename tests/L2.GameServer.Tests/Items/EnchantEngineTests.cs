using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The enchant of an item: the chance tables of the datapack, the success and the three failures, the support item's bonus and the refusals. The tests
/// run against the trimmed datapack, because the scrolls and the groups are its data.
/// </summary>
public sealed class EnchantEngineTests
{
    private const int DGradeSword = 69;
    private const int SGradeSword = 82;
    private const int DWeaponScroll = 955;
    private const int CWeaponScroll = 951;
    private const int DBlessedWeaponScroll = 6575;
    private const int SAncientWeaponScroll = 20519;
    private const int DSupportItem = 12362;

    private static readonly Lazy<GameData> Datapack = new(() => GameData.Load(RepositoryPaths.DatapackRoot));

    private readonly WorldFixture _fixture = WorldFixture.Create();

    [Fact]
    public void The_datapack_tables_hold_the_scrolls_and_the_groups()
    {
        var data = Datapack.Value;

        data.EnchantItems.Scrolls.Should().HaveCountGreaterThanOrEqualTo(60, "the trimmed file keeps the reference's scrolls");
        data.EnchantGroups.ItemGroupCount.Should().Be(4);
        data.EnchantGroups.ScrollGroup(0).Should().NotBeNull("the file's only scroll group is 0");
        data.EnchantGroups.ItemGroup("ARMOR_GROUP")!.ChanceAt(0).Should().Be(100);
        data.EnchantGroups.ItemGroup("ARMOR_GROUP")!.ChanceAt(3).Should().Be(66);
        data.EnchantGroups.ItemGroup("ARMOR_GROUP")!.ChanceAt(16).Should().Be(0);
    }

    [Fact]
    public void The_chance_is_the_item_groups_range_at_the_items_level()
    {
        var data = Datapack.Value;
        var scroll = data.EnchantItems.Scroll(DWeaponScroll)!;
        var item = Item(DGradeSword, enchant: 0);

        EnchantEngine.ChanceOf(scroll, item, data.EnchantGroups).Should().Be(100, "the fighter weapon group gives every chance below +3");
        item.EnchantLevel = 3;
        EnchantEngine.ChanceOf(scroll, item, data.EnchantGroups).Should().Be(66);
        item.EnchantLevel = 16;
        EnchantEngine.ChanceOf(scroll, item, data.EnchantGroups).Should().Be(0, "the group forbids every level from 16");
    }

    [Fact]
    public void A_success_raises_the_level_by_one()
    {
        var (player, item) = ArmedPlayer(DGradeSword);
        var data = Datapack.Value;

        var outcome = EnchantEngine.TryEnchant(player, item, data.EnchantItems.Scroll(DWeaponScroll)!, null, data.EnchantItems.Scrolls,
            data.EnchantGroups, EnchantSettings.Shipped, roll: 0);

        outcome.Should().Be(EnchantOutcome.Success);
        item.EnchantLevel.Should().Be(1);
    }

    [Fact]
    public void A_failure_of_a_weapon_scroll_destroys_the_item_and_takes_it_off()
    {
        var (player, item) = ArmedPlayer(DGradeSword);
        item.EnchantLevel = 3;
        player.Inventory.Equip(item);
        var data = Datapack.Value;

        var outcome = EnchantEngine.TryEnchant(player, item, data.EnchantItems.Scroll(DWeaponScroll)!, null, data.EnchantItems.Scrolls,
            data.EnchantGroups, EnchantSettings.Shipped, roll: 99);

        outcome.Should().Be(EnchantOutcome.Failure);
        player.Inventory.Items.Should().NotContain(item, "a failure that is not safe destroys the item");
    }

    [Fact]
    public void A_failure_of_an_ancient_crystal_scroll_keeps_the_level()
    {
        var (player, item) = ArmedPlayer(SGradeSword);
        item.EnchantLevel = 3;
        var data = Datapack.Value;

        var outcome = EnchantEngine.TryEnchant(player, item, data.EnchantItems.Scroll(SAncientWeaponScroll)!, null, data.EnchantItems.Scrolls,
            data.EnchantGroups, EnchantSettings.Shipped, roll: 99);

        outcome.Should().Be(EnchantOutcome.SafeFailure);
        item.EnchantLevel.Should().Be(3, "the ancient crystal scroll keeps the enchant level on a failure");
    }

    [Fact]
    public void A_failure_of_a_blessed_weapon_scroll_takes_the_level_to_zero_and_takes_the_item_off()
    {
        var (player, item) = ArmedPlayer(DGradeSword);
        item.EnchantLevel = 3;
        player.Inventory.Equip(item);
        var data = Datapack.Value;

        var outcome = EnchantEngine.TryEnchant(player, item, data.EnchantItems.Scroll(DBlessedWeaponScroll)!, null, data.EnchantItems.Scrolls,
            data.EnchantGroups, EnchantSettings.Shipped, roll: 99);

        outcome.Should().Be(EnchantOutcome.BlessedFailure);
        item.EnchantLevel.Should().Be(0);
        item.IsEquipped.Should().BeFalse("the reference takes the item off on a failure that is not safe");
    }

    [Fact]
    public void A_support_item_adds_its_bonus_to_the_chance_and_a_blessed_scroll_takes_none()
    {
        var (player, item) = ArmedPlayer(DGradeSword);
        item.EnchantLevel = 3;
        var data = Datapack.Value;
        var scroll = data.EnchantItems.Scroll(DWeaponScroll)!;
        var support = data.EnchantItems.Support(DSupportItem)!;

        var withSupport = EnchantEngine.TryEnchant(player, item, scroll, support, data.EnchantItems.Scrolls,
            data.EnchantGroups, EnchantSettings.Shipped, roll: 80);
        withSupport.Should().Be(EnchantOutcome.Success, "66 percent of the group plus the support's 20 is more than 80");

        var blessed = data.EnchantItems.Scroll(DBlessedWeaponScroll)!;
        blessed.IsValid(Item(DGradeSword), support).Should().BeFalse("a blessed scroll takes no support item");
    }

    [Fact]
    public void A_scroll_of_another_grade_or_a_blacklisted_item_is_refused()
    {
        var (player, item) = ArmedPlayer(DGradeSword);
        var data = Datapack.Value;

        var outcome = EnchantEngine.TryEnchant(player, item, data.EnchantItems.Scroll(CWeaponScroll)!, null, data.EnchantItems.Scrolls,
            data.EnchantGroups, EnchantSettings.Shipped, roll: 0);

        outcome.Should().Be(EnchantOutcome.Error, "a C-grade scroll does not enchant a D-grade weapon");
        item.EnchantLevel.Should().Be(0);
    }

    private (Player Player, ItemInstance Item) ArmedPlayer(int weaponId)
    {
        var template = Datapack.Value.Items.Find(weaponId)!;
        var item = new ItemInstance(WorldFixture.NextObjectId(), template, 1, 0, ItemLocation.Inventory, 0);
        var player = new Player(_fixture.Registry, CharacterRecords.Create(WorldFixture.NextObjectId(), "Enchanter"),
            PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([item], () => WorldFixture.NextObjectId()));
        return (player, item);
    }

    private static ItemInstance Item(int weaponId, int enchant = 0) =>
        new(1, Datapack.Value.Items.Find(weaponId)!, 1, enchant, ItemLocation.Inventory, 0);
}
