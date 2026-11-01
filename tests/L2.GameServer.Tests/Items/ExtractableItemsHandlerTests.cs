using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Items.Handlers;
using L2.GameServer.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The use of an extractable item: it is spent and gives the products of its <c>capsuled_items</c>, a stackable product as one stack and a non-stackable
/// one as one item for each count. A chance is read as a percentage, and the count is multiplied by <c>RateExtractable</c>.
/// </summary>
public sealed class ExtractableItemsHandlerTests
{
    private const int Soulshot = 1463;
    private const int Sword = 2369;
    private const int PackItem = 9100;

    private static readonly Lazy<GameData> Datapack = new(() => GameData.Load(RepositoryPaths.DatapackRoot));

    [Fact]
    public void A_pack_gives_its_stackable_product_and_is_spent()
    {
        var (player, pack) = PlayerWith([new ExtractableProduct(Soulshot, 10, 10, 100, 0, 0)]);

        Handler().OnItemUse(player, pack, forceUse: false).Should().BeTrue();

        player.Inventory.GetItemCount(PackItem).Should().Be(0, "the pack is spent");
        player.Inventory.GetItemCount(Soulshot).Should().Be(10);
    }

    [Fact]
    public void A_non_stackable_product_is_given_one_item_for_each_count()
    {
        var (player, pack) = PlayerWith([new ExtractableProduct(Sword, 2, 2, 100, 0, 0)]);

        Handler().OnItemUse(player, pack, forceUse: false).Should().BeTrue();

        player.Inventory.Items.Should().HaveCount(2).And.OnlyContain(item => item.ItemId == Sword, "two swords of one item each");
    }

    [Fact]
    public void The_count_is_multiplied_by_the_extractable_rate()
    {
        var (player, pack) = PlayerWith([new ExtractableProduct(Soulshot, 10, 10, 100, 0, 0)], rate: 2);

        Handler().OnItemUse(player, pack, forceUse: false).Should().BeTrue();

        player.Inventory.GetItemCount(Soulshot).Should().Be(20);
    }

    [Fact]
    public void A_product_whose_chance_does_not_pass_gives_nothing()
    {
        var (player, pack) = PlayerWith([new ExtractableProduct(Soulshot, 10, 10, 0, 0, 0)]);

        Handler().OnItemUse(player, pack, forceUse: false).Should().BeTrue();

        player.Inventory.GetItemCount(Soulshot).Should().Be(0);
        player.Inventory.GetItemCount(PackItem).Should().Be(0, "the pack is spent even when it gives nothing, as the reference spends it first");
    }

    [Fact]
    public void A_pack_is_refused_when_the_inventory_is_over_eighty_per_cent_full()
    {
        var (player, pack) = PlayerWith([new ExtractableProduct(Soulshot, 10, 10, 100, 0, 0)], fillers: 65);

        Handler().OnItemUse(player, pack, forceUse: false).Should().BeFalse();

        player.Inventory.GetItemCount(PackItem).Should().Be(1, "the pack stays");
    }

    [Fact]
    public void The_handler_is_keyed_by_the_name_the_datapack_gives_it()
    {
        Handler().Keys.Should().Contain("ExtractableItems");
    }

    private static ExtractableItems Handler() => new(NullLogger<ExtractableItems>.Instance);

    private static (Player Player, ItemInstance Pack) PlayerWith(
        IReadOnlyList<ExtractableProduct> products,
        double rate = 1,
        int fillers = 0)
    {
        var items = Datapack.Value.Items;
        var world = WorldFixture.Create(items: items, itemSettings: new ItemSettings(rate));
        var packTemplate = new ItemTemplate(
            PackItem,
            "Pack",
            ItemKind.EtcItem,
            BodyPart.None,
            Handler: "ExtractableItems",
            DefaultAction: ItemActionType.Peel,
            ExtractableItems: products);
        var pack = new ItemInstance(WorldFixture.NextObjectId(), packTemplate, 1, 0, ItemLocation.Inventory, 0);
        var fillerTemplate = items.Find(Sword)!;
        var inventory = new PlayerInventory([pack], () => WorldFixture.NextObjectId());
        for (var i = 0; i < fillers; i++)
        {
            inventory.AddItem(fillerTemplate, 1);
        }

        var player = new Player(
            world.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Extractor"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            inventory);
        return (player, pack);
    }
}
