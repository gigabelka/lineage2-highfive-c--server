using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Items.Handlers;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The use of an enchant scroll from the client: the scroll becomes the active enchant item, the client is asked to choose the target, and a second use
/// while the target of the first is chosen is refused.
/// </summary>
public sealed class EnchantScrollsHandlerTests
{
    private const int DWeaponScroll = 955;

    private static readonly Lazy<GameData> Datapack = new(() => GameData.Load(RepositoryPaths.DatapackRoot));

    private readonly WorldFixture _fixture = WorldFixture.Create();
    private readonly EnchantScrolls _handler = new();

    [Fact]
    public void Using_a_scroll_makes_it_the_active_item_and_asks_the_client_to_choose_the_target()
    {
        var scroll = Scroll();
        var player = Wearer(scroll);
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;

        var used = _handler.OnItemUse(player, scroll, forceUse: false);

        used.Should().BeTrue();
        player.ActiveEnchantItemId.Should().Be(scroll.ObjectId);
        notifier.EnchantChoices.Should().ContainSingle().Which.Should().Be(DWeaponScroll, "the client is told which scroll it used");
        notifier.Messages.Should().Contain(EnchantScrolls.SelectItemMessage);
    }

    [Fact]
    public void A_second_scroll_while_a_target_is_chosen_is_refused()
    {
        var scroll = Scroll();
        var player = Wearer(scroll);
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;
        player.SetActiveEnchantItemId(scroll.ObjectId);
        player.SetEnchanting(1_700_000_000_000);

        var used = _handler.OnItemUse(player, scroll, forceUse: false);

        used.Should().BeFalse();
        notifier.Messages.Should().Contain(EnchantScrolls.AlreadyEnchantingMessage);
        notifier.EnchantChoices.Should().BeEmpty();
    }

    [Fact]
    public void The_handler_is_keyed_by_the_name_the_datapack_gives_the_scroll()
    {
        _handler.Keys.Should().Contain(Datapack.Value.Items.Find(DWeaponScroll)!.Handler);
    }

    private static ItemInstance Scroll() =>
        new(WorldFixture.NextObjectId(), Datapack.Value.Items.Find(DWeaponScroll)!, 1, 0, ItemLocation.Inventory, 0);

    private Player Wearer(params ItemInstance[] items) =>
        new(
            _fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Enchanter"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory(items, () => WorldFixture.NextObjectId()));
}
