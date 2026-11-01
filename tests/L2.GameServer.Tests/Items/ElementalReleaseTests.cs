using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Items;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The release of an elemental attribute: the price of the reference's table, and the removal of the attribute and of its statistic from a worn item.
/// </summary>
public sealed class ElementalReleaseTests
{
    private readonly WorldFixture _fixture = WorldFixture.Create();

    [Theory]
    [InlineData("S", true, 50_000)]
    [InlineData("S", false, 40_000)]
    [InlineData("S80", true, 100_000)]
    [InlineData("S80", false, 80_000)]
    [InlineData("S84", true, 200_000)]
    [InlineData("S84", false, 160_000)]
    [InlineData("A", true, 0)]
    [InlineData("", false, 0)]
    public void The_price_follows_the_crystal_grade_and_the_kind(string crystalType, bool weapon, long price)
    {
        var item = Item(weapon ? Weapon(crystalType) : Armour(crystalType));

        ElementalRelease.PriceOf(item).Should().Be(price);
    }

    [Fact]
    public void A_worn_item_loses_the_attribute_and_its_statistic()
    {
        var player = Wearer(Item(Weapon("S84")));
        var weapon = player.Inventory.Items[0];
        weapon.SetElement(Elements.Fire, 20);
        player.Inventory.Equip(weapon);
        player.AttackElementValue(Elements.Fire).Should().Be(20);

        ElementalRelease.Release(player, weapon, Elements.Fire).Should().BeTrue();

        weapon.Elementals.Should().BeEmpty();
        player.AttackElementValue(Elements.Fire).Should().Be(0, "the attribute comes off the character with the item's attribute");
    }

    [Fact]
    public void An_element_the_item_does_not_have_is_not_released()
    {
        var player = Wearer(Item(Armour("S")));
        var armour = player.Inventory.Items[0];
        armour.SetElement(Elements.Water, 6);

        ElementalRelease.Release(player, armour, Elements.Fire).Should().BeFalse();

        armour.Elementals.Should().ContainSingle().Which.Element.Should().Be(Elements.Water);
    }

    private static ItemTemplate Weapon(string crystalType) =>
        new(1, "Sword", ItemKind.Weapon, BodyPart.RHand, CrystalType: crystalType);

    private static ItemTemplate Armour(string crystalType) =>
        new(2, "Chest", ItemKind.Armor, BodyPart.Chest, CrystalType: crystalType);

    private static ItemInstance Item(ItemTemplate template) =>
        new(WorldFixture.NextObjectId(), template, 1, 0, ItemLocation.Inventory, 0);

    private Player Wearer(ItemInstance item) =>
        new(_fixture.Registry, CharacterRecords.Create(WorldFixture.NextObjectId(), "Wearer", account: "account"), PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps,
            new PlayerInventory([item], () => WorldFixture.NextObjectId()));
}
