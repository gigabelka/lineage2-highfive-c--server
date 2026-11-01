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
/// The elemental attributes of an item: the table of the stones, the value an item holds and the entry the client shows, and the statistics a worn attribute
/// adds to the character and takes away with the item.
/// </summary>
public sealed class ElementalItemsTests
{
    private readonly WorldFixture _fixture = WorldFixture.Create();

    [Fact]
    public void The_shipped_elemental_table_holds_its_thirty_items_and_their_kinds()
    {
        var data = Shipped();

        data.Count.Should().Be(30);
        data.Find(9546).Should().Be(new ElementalItem(9546, Elements.Fire, ElementalItemType.Stone));
        data.Find(9547).Should().Be(new ElementalItem(9547, Elements.Water, ElementalItemType.Stone));
        data.Find(9552).Should().Be(new ElementalItem(9552, Elements.Fire, ElementalItemType.Crystal));
        data.Find(9564).Should().Be(new ElementalItem(9564, Elements.Fire, ElementalItemType.Energy));
        data.ElementOf(9552).Should().Be(Elements.Fire);
        data.ElementOf(57).Should().Be(Elements.None, "an item the table does not name bestows no element");
    }

    [Fact]
    public void The_kinds_reach_the_levels_the_reference_gives_them()
    {
        ElementalItemType.Stone.MaxLevel().Should().Be(3);
        ElementalItemType.RoughOre.MaxLevel().Should().Be(3);
        ElementalItemType.Crystal.MaxLevel().Should().Be(6);
        ElementalItemType.Jewel.MaxLevel().Should().Be(9);
        ElementalItemType.Energy.MaxLevel().Should().Be(12);
    }

    [Fact]
    public void An_element_is_set_replaced_and_cleared()
    {
        var item = Item(Weapon());

        item.SetElement(Elements.Fire, 20);
        item.SetElement(Elements.Water, 6);
        item.SetElement(Elements.Fire, 25);

        item.Elementals.Should().HaveCount(2, "the second fire attribute replaced the value of the first");
        item.GetElemental(Elements.Fire)!.Value.Should().Be(25);
        item.AttackElementType.Should().Be(Elements.Fire, "the first attribute is the weapon's attack element");
        item.AttackElementPower.Should().Be(25);

        item.ClearElement(Elements.Fire).Should().BeTrue();
        item.AttackElementType.Should().Be(Elements.Water, "the remaining attribute becomes the first one");
        item.ClearElement(Elements.None).Should().BeTrue();
        item.Elementals.Should().BeEmpty();
        item.AttackElementType.Should().Be(ItemInstance.NoElement);
    }

    [Fact]
    public void An_armour_holds_a_resistance_for_each_element_and_a_weapon_holds_none()
    {
        var armour = Item(Armour());
        armour.SetElement(Elements.Water, 6);
        armour.SetElement(Elements.Dark, 12);

        armour.ElementDefenceValue(Elements.Water).Should().Be(6);
        armour.ElementDefenceValue(Elements.Dark).Should().Be(12);
        armour.ElementDefenceValue(Elements.Fire).Should().Be(0);
        armour.AttackElementType.Should().Be(ItemInstance.NoElement, "only a weapon has an attack element");

        var weapon = Item(Weapon());
        weapon.SetElement(Elements.Fire, 20);
        weapon.ElementDefenceValue(Elements.Fire).Should().Be(0, "only an armour has a resistance");
    }

    [Fact]
    public void A_template_with_an_attribute_of_its_own_gives_the_client_values_instead_of_the_item_s()
    {
        var template = Armour() with
        {
            BaseElements = [new Elemental(Elements.Fire, 10)],
        };
        var armour = Item(template);
        armour.SetElement(Elements.Water, 6);

        armour.ElementDefenceValue(Elements.Fire).Should().Be(10, "the template's attribute is shown");
        armour.ElementDefenceValue(Elements.Water).Should().Be(0, "a template with attributes hides the item's");
    }

    [Fact]
    public void A_worn_weapon_attack_element_is_the_character_s_attack_element_and_comes_off_with_the_weapon()
    {
        var player = Wearer(Item(Weapon()));
        var weapon = player.Inventory.Items[0];
        weapon.SetElement(Elements.Fire, 20);
        player.Inventory.Equip(weapon);

        player.AttackElement.Should().Be(Elements.Fire);
        player.AttackElementValue(Elements.Fire).Should().Be(20);

        player.Inventory.Unequip(weapon);

        player.AttackElement.Should().Be(-2, "without an element the attack has none");
        player.AttackElementValue(Elements.Fire).Should().Be(0);
    }

    [Fact]
    public void A_worn_armour_resistance_is_added_and_taken_away_with_the_armour()
    {
        var player = Wearer(Item(Armour()));
        var armour = player.Inventory.Items[0];
        armour.SetElement(Elements.Water, 6);
        player.Inventory.Equip(armour);

        player.DefenseElementValue(Elements.Water).Should().Be(6);

        player.Inventory.Unequip(armour);

        player.DefenseElementValue(Elements.Water).Should().Be(0);
    }

    [Fact]
    public void A_change_of_the_attribute_while_worn_moves_the_statistic()
    {
        var player = Wearer(Item(Weapon()));
        var weapon = player.Inventory.Items[0];
        weapon.SetElement(Elements.Fire, 20);
        player.Inventory.Equip(weapon);

        weapon.SetElement(Elements.Fire, 25);
        weapon.UpdateElementBonus(player);

        player.AttackElementValue(Elements.Fire).Should().Be(25, "the value is replaced, not added twice");
    }

    private static ElementalAttributeData Shipped()
    {
        var root = RepositoryPaths.DatapackRoot;
        var items = new ItemTemplates(Path.Combine(root, "data", "stats", "items"));
        return ElementalAttributeData.Load(Path.Combine(root, "data", "ElementalAttributeData.xml"), items);
    }

    private static ItemTemplate Weapon() => new(1, "Sword", ItemKind.Weapon, BodyPart.RHand, ElementEnabled: true);

    private static ItemTemplate Armour() => new(2, "Chest", ItemKind.Armor, BodyPart.Chest, ElementEnabled: true);

    private static ItemInstance Item(ItemTemplate template) =>
        new(WorldFixture.NextObjectId(), template, 1, 0, ItemLocation.Inventory, 0);

    private Player Wearer(ItemInstance item) =>
        new(_fixture.Registry, CharacterRecords.Create(WorldFixture.NextObjectId(), "Wearer", account: "account"), PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps,
            new PlayerInventory([item], () => WorldFixture.NextObjectId()));
}
