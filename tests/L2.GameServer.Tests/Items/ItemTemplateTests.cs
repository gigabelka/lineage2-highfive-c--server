using FluentAssertions;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Items;

public sealed class ItemTemplateTests
{
    [Fact]
    public void A_weapon_is_the_weapon_type_and_can_be_worn()
    {
        var sword = new ItemTemplate(2369, "Squire's Sword", ItemKind.Weapon, BodyPart.RHand);

        sword.Type2.Should().Be(ItemTemplate.Type2Weapon);
        sword.IsEquipable.Should().BeTrue();
    }

    [Theory]
    [InlineData(BodyPart.Chest, ItemTemplate.Type2ShieldArmor)]
    [InlineData(BodyPart.Legs, ItemTemplate.Type2ShieldArmor)]
    [InlineData(BodyPart.Neck, ItemTemplate.Type2Accessory)]
    [InlineData(BodyPart.LREar, ItemTemplate.Type2Accessory)]
    [InlineData(BodyPart.LRFinger, ItemTemplate.Type2Accessory)]
    [InlineData(BodyPart.RBracelet, ItemTemplate.Type2Accessory)]
    public void Armour_is_shield_and_armour_unless_it_is_jewellery(BodyPart part, int type2) =>
        new ItemTemplate(1146, "Armour", ItemKind.Armor, part).Type2.Should().Be(type2);

    [Fact]
    public void Adena_and_ancient_adena_are_money()
    {
        new ItemTemplate(57, "Adena", ItemKind.EtcItem, BodyPart.None).Type2.Should().Be(ItemTemplate.Type2Money);
        new ItemTemplate(5575, "Ancient Adena", ItemKind.EtcItem, BodyPart.None).Type2.Should().Be(ItemTemplate.Type2Money);
    }

    [Fact]
    public void Any_other_etc_item_is_the_other_type()
    {
        new ItemTemplate(5588, "Tutorial Guide", ItemKind.EtcItem, BodyPart.None).Type2.Should().Be(ItemTemplate.Type2Other);
    }

    [Fact]
    public void An_etc_item_can_never_be_worn_even_with_a_body_part()
    {
        new ItemTemplate(5588, "Tutorial Guide", ItemKind.EtcItem, BodyPart.Chest).IsEquipable.Should().BeFalse();
    }

    [Fact]
    public void A_piece_of_armour_with_no_body_part_cannot_be_worn()
    {
        new ItemTemplate(1, "Odd", ItemKind.Armor, BodyPart.None).IsEquipable.Should().BeFalse();
    }
}
