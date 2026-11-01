using FluentAssertions;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>The container of a character's items: adding a count, stacking it, destroying it, and the weight of what it holds.</summary>
public sealed class ItemContainerTests
{
    private readonly ItemTemplate _arrow = new(17, "Arrow", ItemKind.EtcItem, BodyPart.None, Weight: 1, Stackable: true, EtcType: EtcItemType.Arrow);
    private readonly ItemTemplate _sword = new(2369, "Squire's Sword", ItemKind.Weapon, BodyPart.RHand, Weight: 1600);
    private int _nextId = 100;

    [Fact]
    public void A_stackable_item_joins_the_stack_of_its_id()
    {
        var inventory = new PlayerInventory([], () => _nextId++);
        var first = inventory.AddItem(_arrow, 10);

        var second = inventory.AddItem(_arrow, 5);

        second.Should().BeSameAs(first, "the arrows stack");
        first.Count.Should().Be(15);
        inventory.Items.Should().ContainSingle();
    }

    [Fact]
    public void A_new_item_gets_a_new_object_id_and_the_first_free_place_after_the_others()
    {
        var inventory = new PlayerInventory([], () => _nextId++);

        var sword = inventory.AddItem(_sword, 1);
        var second = inventory.AddItem(_sword, 1);

        sword.ObjectId.Should().NotBe(second.ObjectId, "each item has its own object id");
        sword.Slot.Should().Be(0);
        second.Slot.Should().Be(1, "it takes the place after the first");
    }

    [Fact]
    public void Destroying_part_of_a_stack_leaves_the_rest_and_destroying_all_of_it_removes_the_stack()
    {
        var inventory = new PlayerInventory([], () => _nextId++);
        var arrows = inventory.AddItem(_arrow, 3);

        inventory.DestroyItem(arrows, 2);
        arrows.Count.Should().Be(1);

        inventory.DestroyItem(arrows, 1);
        inventory.Items.Should().BeEmpty("the stack reached zero and left the inventory");
        inventory.GetItemCount(_arrow.Id).Should().Be(0);
    }

    [Fact]
    public void The_weight_is_the_weight_of_each_item_times_its_count()
    {
        var inventory = new PlayerInventory([], () => _nextId++);
        inventory.AddItem(_sword, 2);
        inventory.AddItem(_arrow, 40);

        inventory.Weight.Should().Be(1600 * 2 + 40);
    }

    [Fact]
    public void An_item_that_is_given_to_the_container_keeps_its_object_id_and_place()
    {
        var given = new ItemInstance(7, _sword, 1, 0, ItemLocation.Paperdoll, 5);
        var inventory = new PlayerInventory([given]);

        inventory.ItemInSlot(5).Should().BeSameAs(given);
        inventory.Items.Should().ContainSingle(item => item.ObjectId == 7);
    }
}
