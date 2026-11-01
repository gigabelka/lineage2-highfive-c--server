using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The paperdoll rules: where an item goes, what it displaces, and what it cannot do. Each rule is the reference's: a two-handed weapon and a shield do not go
/// together, a full armour takes the legs, and a ring or an earring takes the free one of its pair.
/// </summary>
public sealed class PaperdollEquipTests
{
    private int _nextId = 9000;

    [Fact]
    public void Equipping_a_weapon_puts_it_in_the_right_hand_and_unequipping_returns_it_to_the_inventory()
    {
        var sword = Carried(Item(2369, ItemKind.Weapon, BodyPart.RHand));
        var inventory = new PlayerInventory([sword], () => _nextId++);

        inventory.Equip(sword).Should().BeTrue();
        sword.IsEquipped.Should().BeTrue();
        sword.Slot.Should().Be(Paperdoll.RightHand);
        inventory.Weapon.Should().BeSameAs(sword);

        inventory.Unequip(sword).Should().BeTrue();
        sword.IsEquipped.Should().BeFalse("it is in the inventory again");
        sword.Location.Should().Be(ItemLocation.Inventory);
        inventory.Weapon.Should().BeNull();
    }

    [Fact]
    public void A_two_handed_weapon_takes_the_right_hand_and_takes_the_shield_off()
    {
        var shield = Carried(Item(641, ItemKind.Armor, BodyPart.LHand, armor: ArmorType.Shield));
        var greatSword = Carried(Item(3, ItemKind.Weapon, BodyPart.LRHand));
        var inventory = new PlayerInventory([shield, greatSword], () => _nextId++);
        inventory.Equip(shield);

        inventory.Equip(greatSword).Should().BeTrue();

        inventory.Weapon.Should().BeSameAs(greatSword);
        inventory.ItemInSlot(Paperdoll.LeftHand).Should().BeNull("a two-handed weapon leaves the left hand empty");
        shield.IsEquipped.Should().BeFalse();
    }

    [Fact]
    public void A_shield_takes_a_two_handed_weapon_off_the_right_hand()
    {
        var greatSword = Carried(Item(3, ItemKind.Weapon, BodyPart.LRHand));
        var shield = Carried(Item(641, ItemKind.Armor, BodyPart.LHand, armor: ArmorType.Shield));
        var inventory = new PlayerInventory([greatSword, shield], () => _nextId++);
        inventory.Equip(greatSword);

        inventory.Equip(shield).Should().BeTrue();

        shield.IsEquipped.Should().BeTrue();
        greatSword.IsEquipped.Should().BeFalse("a shield and a two-handed weapon do not go together");
        inventory.Weapon.Should().BeNull();
    }

    [Fact]
    public void A_full_armour_takes_the_chest_and_the_legs_and_legs_take_the_full_armour_off()
    {
        var full = Carried(Item(1, ItemKind.Armor, BodyPart.FullArmor));
        var legs = Carried(Item(2, ItemKind.Armor, BodyPart.Legs));
        var inventory = new PlayerInventory([full, legs], () => _nextId++);
        inventory.Equip(legs);

        inventory.Equip(full).Should().BeTrue();
        inventory.ItemInSlot(Paperdoll.Chest).Should().BeSameAs(full);
        legs.IsEquipped.Should().BeFalse("the full armour covers the legs");

        inventory.Equip(legs).Should().BeTrue();
        full.IsEquipped.Should().BeFalse("legs replace the full armour's lower half");
        inventory.ItemInSlot(Paperdoll.Legs).Should().BeSameAs(legs);
    }

    [Fact]
    public void The_first_ring_takes_the_right_finger_and_the_second_takes_the_left()
    {
        var first = Carried(Item(10, ItemKind.Armor, BodyPart.RFinger));
        var second = Carried(Item(11, ItemKind.Armor, BodyPart.RFinger));
        var inventory = new PlayerInventory([first, second], () => _nextId++);

        inventory.Equip(first);
        inventory.Equip(second);

        inventory.ItemInSlot(Paperdoll.Rfinger).Should().BeSameAs(first);
        inventory.ItemInSlot(Paperdoll.Lfinger).Should().BeSameAs(second);
    }

    [Fact]
    public void A_third_ring_takes_the_slot_of_the_first_when_both_are_worn()
    {
        var first = Carried(Item(10, ItemKind.Armor, BodyPart.RFinger));
        var second = Carried(Item(11, ItemKind.Armor, BodyPart.RFinger));
        var third = Carried(Item(12, ItemKind.Armor, BodyPart.RFinger));
        var inventory = new PlayerInventory([first, second, third], () => _nextId++);
        inventory.Equip(first);
        inventory.Equip(second);

        inventory.Equip(third).Should().BeTrue();

        third.IsEquipped.Should().BeTrue();
        first.IsEquipped.Should().BeFalse("the third ring takes the first ring's finger");
        second.IsEquipped.Should().BeTrue();
    }

    [Fact]
    public void An_item_that_cannot_be_worn_is_not_equipped()
    {
        var etc = Carried(Item(57, ItemKind.EtcItem, BodyPart.None));
        var inventory = new PlayerInventory([etc], () => _nextId++);

        inventory.Equip(etc).Should().BeFalse();
        etc.IsEquipped.Should().BeFalse();
    }

    [Fact]
    public void An_item_the_character_does_not_carry_is_not_equipped()
    {
        var stranger = Item(2369, ItemKind.Weapon, BodyPart.RHand);
        var inventory = new PlayerInventory([], () => _nextId++);

        inventory.Equip(new ItemInstance(5, stranger, 1, 0, ItemLocation.Inventory, 0)).Should().BeFalse("it is not in this inventory");
    }

    private static ItemInstance Carried(ItemTemplate template) => new(0, template, 1, 0, ItemLocation.Inventory, 0);

    private int NextId() => _nextId++;

    private static ItemTemplate Item(int id, ItemKind kind, BodyPart part, ArmorType armor = ArmorType.None) =>
        new(id, $"Item {id}", kind, part, ArmorType: armor);
}
