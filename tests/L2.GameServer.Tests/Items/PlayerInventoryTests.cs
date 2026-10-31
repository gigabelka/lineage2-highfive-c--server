using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Items;

public sealed class PlayerInventoryTests
{
    private static readonly ItemTemplate Sword = new(2369, "Squire's Sword", ItemKind.Weapon, BodyPart.RHand);
    private static readonly ItemTemplate Dagger = new(10, "Dagger", ItemKind.Weapon, BodyPart.RHand);

    [Fact]
    public void An_item_is_found_in_the_paperdoll_slot_it_is_worn_in_and_not_by_an_inventory_slot_of_the_same_number()
    {
        var inventory = new PlayerInventory(
        [
            new ItemInstance(1, Sword, 1, 0, ItemLocation.Paperdoll, Paperdoll.RightHand),
            new ItemInstance(2, Dagger, 1, 0, ItemLocation.Inventory, Paperdoll.RightHand),
        ]);

        inventory.ItemInSlot(Paperdoll.RightHand)!.ObjectId.Should().Be(1);
        inventory.ItemInSlot(Paperdoll.Chest).Should().BeNull("nothing is worn on the chest");
        inventory.Weapon!.ObjectId.Should().Be(1, "the weapon is the item worn in the right hand");
    }

    [Fact]
    public void An_inventory_with_nothing_worn_has_no_weapon()
    {
        var inventory = new PlayerInventory([new ItemInstance(2, Dagger, 1, 0, ItemLocation.Inventory, 0)]);

        inventory.Weapon.Should().BeNull();
        inventory.Items.Should().HaveCount(1, "the dagger is carried");
    }
}
