using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The attribute enchant of <see cref="AttributeEnchant"/>: the power each stone adds, the levels its kind reaches, the opposite element of an armour, the
/// three attributes an armour may hold, the roll that decides the attempt and the state it leaves behind.
/// </summary>
public sealed class AttributeEnchantTests
{
    private const int FireStone = 9546;
    private const int WaterStone = 9547;
    private const int FireEnergy = 9564;

    private static readonly Lazy<(ItemTemplates Items, ElementalAttributeData Data)> Table = new(BuildTable);

    private readonly WorldFixture _fixture = WorldFixture.Create();

    [Fact]
    public void The_first_stone_raises_a_weapon_by_twenty_and_is_spent()
    {
        var (player, target, stone) = Setup(Weapon(), FireStone);

        var result = Run(player, target, chance: 100, roll: 0);

        result.Status.Should().Be(AttributeEnchantStatus.Attempted);
        result.Success.Should().BeTrue();
        result.PowerToAdd.Should().Be(20);
        result.Message.Should().Contain("Fire");
        target.GetElemental(Elements.Fire)!.Value.Should().Be(20);
        stone.Count.Should().Be(4, "one stone is spent");
        player.ActiveEnchantAttrItemId.Should().Be(Player.NoObject);
        result.Changes.Should().HaveCount(2, "the stone and the item changed");
    }

    [Fact]
    public void The_next_stone_of_the_same_element_adds_five()
    {
        var (player, target, _) = Setup(Weapon(), FireStone);
        target.SetElement(Elements.Fire, 20);

        var result = Run(player, target, chance: 100, roll: 0);

        result.PowerToAdd.Should().Be(5);
        target.GetElemental(Elements.Fire)!.Value.Should().Be(25);
    }

    [Fact]
    public void A_stone_stops_at_the_highest_level_its_kind_reaches()
    {
        var (player, target, _) = Setup(Weapon(), FireEnergy);
        target.SetElement(Elements.Fire, 598);

        var result = Run(player, target, chance: 100, roll: 0);

        result.PowerToAdd.Should().Be(2, "the energy reaches 600 and no more");
        target.GetElemental(Elements.Fire)!.Value.Should().Be(600);
    }

    [Fact]
    public void An_armour_receives_the_element_opposite_to_the_stone_s()
    {
        var (player, target, _) = Setup(Armour(), FireStone);

        var result = Run(player, target, chance: 100, roll: 0);

        result.Success.Should().BeTrue();
        result.PowerToAdd.Should().Be(6, "an armour's attribute adds six of resistance");
        target.GetElemental(Elements.Water)!.Value.Should().Be(6, "a fire stone raises the resistance to water");
        target.GetElemental(Elements.Fire).Should().BeNull();
    }

    [Fact]
    public void An_armour_holds_three_attributes_and_refuses_a_fourth()
    {
        var (player, target, stone) = Setup(Armour(), 0);
        target.SetElement(Elements.Water, 6);
        target.SetElement(Elements.Earth, 6);
        target.SetElement(Elements.Dark, 6);

        var result = Run(player, target, chance: 100, roll: 0);

        result.Status.Should().Be(AttributeEnchantStatus.Refused);
        result.Message.Should().Be(AttributeEnchant.WrongElementMessage);
        stone.Count.Should().Be(5, "the refused stone is not spent");
        target.Elementals.Should().HaveCount(3);
    }

    [Fact]
    public void An_armour_refuses_the_opposite_attribute()
    {
        var (player, target, stone) = Setup(Armour(), WaterStone);
        target.SetElement(Elements.Water, 6);

        var result = Run(player, target, chance: 100, roll: 0);

        result.Status.Should().Be(AttributeEnchantStatus.Refused);
        stone.Count.Should().Be(5);
    }

    [Fact]
    public void A_failed_roll_spends_the_stone_and_adds_nothing()
    {
        var (player, target, stone) = Setup(Weapon(), FireStone);

        var result = Run(player, target, chance: 0, roll: 99);

        result.Status.Should().Be(AttributeEnchantStatus.Attempted);
        result.Success.Should().BeFalse();
        result.PowerToAdd.Should().Be(20, "the client is told the power the attempt would have added");
        target.Elementals.Should().BeEmpty();
        stone.Count.Should().Be(4);
        result.Message.Should().Be(AttributeEnchant.FailedMessage);
        player.ActiveEnchantAttrItemId.Should().Be(Player.NoObject);
    }

    [Fact]
    public void A_cancelled_request_changes_nothing()
    {
        var (player, target, stone) = Setup(Weapon(), FireStone);

        var result = AttributeEnchant.Run(player, -1, Table.Value.Data, Settings(100), 0);

        result.Status.Should().Be(AttributeEnchantStatus.Cancelled);
        stone.Count.Should().Be(5);
        target.Elementals.Should().BeEmpty();
        player.ActiveEnchantAttrItemId.Should().Be(Player.NoObject);
    }

    [Fact]
    public void A_request_with_no_active_stone_is_cancelled()
    {
        var (player, target, stone) = Setup(Weapon(), FireStone);
        player.SetActiveEnchantAttrItemId(Player.NoObject);

        var result = Run(player, target, chance: 100, roll: 0);

        result.Status.Should().Be(AttributeEnchantStatus.Cancelled);
        stone.Count.Should().Be(5);
    }

    [Fact]
    public void An_item_that_cannot_receive_an_attribute_is_refused_and_the_stone_is_kept()
    {
        var (player, target, stone) = Setup(Weapon(elementEnabled: false), FireStone);

        var result = Run(player, target, chance: 100, roll: 0);

        result.Status.Should().Be(AttributeEnchantStatus.Refused);
        result.Message.Should().Be(AttributeEnchant.NotElementableMessage);
        stone.Count.Should().Be(5);
        target.Elementals.Should().BeEmpty();
    }

    private static AttributeEnchantResult Run(Player player, ItemInstance target, double chance, double roll) =>
        AttributeEnchant.Run(player, target.ObjectId, Table.Value.Data, Settings(chance), roll);

    private (Player Player, ItemInstance Target, ItemInstance Stone) Setup(ItemTemplate targetTemplate, int stoneId)
    {
        var target = new ItemInstance(WorldFixture.NextObjectId(), targetTemplate, 1, 0, ItemLocation.Inventory, 0);
        var stoneTemplate = stoneId == 0 ? Table.Value.Items.Find(WaterStone)! : Table.Value.Items.Find(stoneId)!;
        var stone = new ItemInstance(WorldFixture.NextObjectId(), stoneTemplate, 5, 0, ItemLocation.Inventory, 1);
        var player = new Player(
            _fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Enchanter", account: "account"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory([target, stone], () => WorldFixture.NextObjectId()));
        player.SetActiveEnchantAttrItemId(stone.ObjectId);
        return (player, target, stone);
    }

    private static EnchantSettings Settings(double chance) =>
        new(false, new HashSet<int>(), ElementStoneChance: chance, ElementCrystalChance: chance, ElementJewelChance: chance, ElementEnergyChance: chance);

    private static ItemTemplate Weapon(bool elementEnabled = true) => new(1, "Sword", ItemKind.Weapon, BodyPart.RHand, ElementEnabled: elementEnabled);

    private static ItemTemplate Armour() => new(2, "Chest", ItemKind.Armor, BodyPart.Chest, ElementEnabled: true);

    /// <summary>A small item set and the elemental table over it: a fire and a water stone and a fire energy.</summary>
    private static (ItemTemplates Items, ElementalAttributeData Data) BuildTable()
    {
        var root = Directory.CreateTempSubdirectory("l2-elements-").FullName;
        var items = Path.Combine(root, "items");
        Directory.CreateDirectory(items);
        File.WriteAllText(Path.Combine(items, "09000-09999.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <item id="9546" type="EtcItem" name="Fire Stone"><set name="bodypart" val="none" /></item>
              <item id="9547" type="EtcItem" name="Water Stone"><set name="bodypart" val="none" /></item>
              <item id="9564" type="EtcItem" name="Fire Energy"><set name="bodypart" val="none" /></item>
            </list>
            """);
        var file = Path.Combine(root, "ElementalAttributeData.xml");
        File.WriteAllText(file, """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <item id="9546" elemental="FIRE" type="STONE" />
              <item id="9547" elemental="WATER" type="STONE" />
              <item id="9564" elemental="FIRE" type="ENERGY" />
            </list>
            """);
        var templates = new ItemTemplates(items);
        return (templates, ElementalAttributeData.Load(file, templates));
    }
}
