using FluentAssertions;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The consumption of a count of an item by its id: the count is taken from the stacks in turn, and nothing is taken when the container holds fewer.
/// </summary>
public sealed class ConsumeItemTests
{
    /// <summary>A stackable etc item of the test datapack.</summary>
    private const int Reagent = 5588;

    [Fact]
    public void A_count_is_taken_from_the_stacks_in_turn_and_a_count_that_is_not_held_takes_nothing()
    {
        var template = TestDatapack.Shared.Items.Find(Reagent)!;
        var inventory = new PlayerInventory(
        [
            new ItemInstance(WorldFixture.NextObjectId(), template, 2, 0, ItemLocation.Inventory, 0),
            new ItemInstance(WorldFixture.NextObjectId(), template, 3, 0, ItemLocation.Inventory, 1),
        ]);

        inventory.ConsumeItem(Reagent, 4).Should().BeTrue("five are held");
        inventory.GetItemCount(Reagent).Should().Be(1);

        inventory.ConsumeItem(Reagent, 2).Should().BeFalse("only one is held, so nothing is taken");
        inventory.GetItemCount(Reagent).Should().Be(1);
    }

    [Fact]
    public void A_stack_that_is_taken_to_zero_leaves_the_inventory()
    {
        var template = TestDatapack.Shared.Items.Find(Reagent)!;
        var inventory = new PlayerInventory([new ItemInstance(WorldFixture.NextObjectId(), template, 2, 0, ItemLocation.Inventory, 0)]);

        inventory.ConsumeItem(Reagent, 2).Should().BeTrue();

        inventory.Items.Should().BeEmpty();
    }
}
