using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The client's request to enchant: the checks the reference's <c>RequestEnchantItem</c> makes around the attempt, the spending of the scroll and the
/// support item, and the changes the client is told. The tests run against the trimmed datapack, because the scrolls and the groups are its data.
/// </summary>
public sealed class EnchantAttemptTests
{
    private const int DGradeSword = 69;
    private const int DWeaponScroll = 955;
    private const int DSupportItem = 12362;

    private const long Now = 1_700_000_000_000;

    private static readonly Lazy<GameData> Datapack = new(() => GameData.Load(RepositoryPaths.DatapackRoot));

    private readonly WorldFixture _fixture = WorldFixture.Create();

    [Fact]
    public void The_attempt_after_the_delay_succeeds_and_spends_one_scroll()
    {
        var (player, weapon, scroll, support) = Armed(rollTarget: true);
        scroll.Count = 3;
        support.Count = 2;

        var result = EnchantAttempt.Run(player, weapon.ObjectId, Datapack.Value, EnchantSettings.Shipped, Now + 2000, roll: 0);

        result.Status.Should().Be(EnchantRequestStatus.Attempted);
        result.Outcome.Should().Be(EnchantOutcome.Success);
        result.ResultCode.Should().Be(EnchantResultCode.Success);
        weapon.EnchantLevel.Should().Be(1);
        scroll.Count.Should().Be(2, "the scroll is spent for the attempt");
        support.Count.Should().Be(1, "the support item is spent too when one was chosen");
        result.Changes.Should().Contain(change => change.Item == scroll && change.Kind == ItemUpdateKind.Modified);
        result.Changes.Should().Contain(change => change.Item == weapon && change.Kind == ItemUpdateKind.Modified);
    }

    [Fact]
    public void An_attempt_before_the_two_seconds_is_refused_and_spends_nothing()
    {
        var (player, weapon, scroll, _) = Armed(rollTarget: true, withSupport: false);
        scroll.Count = 3;

        var result = EnchantAttempt.Run(player, weapon.ObjectId, Datapack.Value, EnchantSettings.Shipped, Now + 1999, roll: 0);

        result.Status.Should().Be(EnchantRequestStatus.Refused);
        result.Message.Should().Be(EnchantAttempt.TooSoonMessage);
        scroll.Count.Should().Be(3);
        weapon.EnchantLevel.Should().Be(0);
    }

    [Fact]
    public void A_missing_target_cancels_the_enchant_and_spends_nothing()
    {
        var (player, _, scroll, _) = Armed(rollTarget: true, withSupport: false);
        scroll.Count = 3;

        var result = EnchantAttempt.Run(player, 999_999, Datapack.Value, EnchantSettings.Shipped, Now + 5000, roll: 0);

        result.Status.Should().Be(EnchantRequestStatus.Refused);
        result.Message.Should().Be(EnchantAttempt.CancelledMessage);
        scroll.Count.Should().Be(3);
    }

    [Fact]
    public void A_scroll_the_table_does_not_hold_is_ignored()
    {
        var sword = Datapack.Value.Items.Find(DGradeSword)!;
        var weapon = new ItemInstance(WorldFixture.NextObjectId(), sword, 1, 0, ItemLocation.Inventory, 0);
        var notAScroll = new ItemInstance(WorldFixture.NextObjectId(), sword, 1, 0, ItemLocation.Inventory, 1);
        var player = Wearer([weapon, notAScroll]);
        player.SetActiveEnchantItemId(notAScroll.ObjectId);
        player.SetEnchanting(Now);

        var result = EnchantAttempt.Run(player, weapon.ObjectId, Datapack.Value, EnchantSettings.Shipped, Now + 5000, roll: 0);

        result.Status.Should().Be(EnchantRequestStatus.Ignored, "the reference returns without touching the character");
        weapon.EnchantLevel.Should().Be(0);
    }

    [Fact]
    public void A_failure_destroys_the_item_and_reports_it_removed()
    {
        var (player, weapon, _, _) = Armed(rollTarget: true, withSupport: false, enchant: 3);

        var result = EnchantAttempt.Run(player, weapon.ObjectId, Datapack.Value, EnchantSettings.Shipped, Now + 5000, roll: 99);

        result.Status.Should().Be(EnchantRequestStatus.Attempted);
        result.Outcome.Should().Be(EnchantOutcome.Failure);
        result.ResultCode.Should().Be(EnchantResultCode.Destruction);
        player.Inventory.Items.Should().NotContain(weapon);
        result.Changes.Should().Contain(change => change.Item == weapon && change.Kind == ItemUpdateKind.Removed);
    }

    [Fact]
    public void Clearing_the_scroll_clears_the_support_item_and_the_time()
    {
        var (player, _, _, _) = Armed(rollTarget: true);

        player.IsEnchanting.Should().BeTrue();
        player.ActiveEnchantSupportItemId.Should().NotBe(Player.NoObject);

        player.SetActiveEnchantItemId(Player.NoObject);

        player.ActiveEnchantItemId.Should().Be(Player.NoObject);
        player.ActiveEnchantSupportItemId.Should().Be(Player.NoObject);
        player.ActiveEnchantTimestamp.Should().Be(0);
        player.IsEnchanting.Should().BeFalse();
    }

    private (Player Player, ItemInstance Weapon, ItemInstance Scroll, ItemInstance Support) Armed(
        bool rollTarget,
        bool withSupport = true,
        int enchant = 0)
    {
        var items = Datapack.Value.Items;
        var weapon = new ItemInstance(WorldFixture.NextObjectId(), items.Find(DGradeSword)!, 1, enchant, ItemLocation.Inventory, 0);
        var scroll = new ItemInstance(WorldFixture.NextObjectId(), items.Find(DWeaponScroll)!, 1, 0, ItemLocation.Inventory, 1);
        var support = new ItemInstance(WorldFixture.NextObjectId(), items.Find(DSupportItem)!, 1, 0, ItemLocation.Inventory, 2);
        var player = Wearer(withSupport ? [weapon, scroll, support] : [weapon, scroll]);
        player.SetActiveEnchantItemId(scroll.ObjectId);
        if (withSupport)
        {
            player.SetActiveEnchantSupportItemId(support.ObjectId);
        }

        if (rollTarget)
        {
            player.SetEnchanting(Now);
        }

        return (player, weapon, scroll, support);
    }

    private Player Wearer(params ItemInstance[] items) =>
        new(
            _fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Enchanter"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory(items, () => WorldFixture.NextObjectId()));
}
