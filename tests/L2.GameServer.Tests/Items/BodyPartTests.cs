using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Items;

public sealed class BodyPartTests
{
    [Theory]
    [InlineData("rhand", BodyPart.RHand)]
    [InlineData("rear;lear", BodyPart.LREar)]
    [InlineData("rbracelet", BodyPart.RBracelet)]
    [InlineData("onepiece", BodyPart.FullArmor)]
    [InlineData("dhair", BodyPart.HairAll)]
    [InlineData("waist", BodyPart.Belt)]
    public void A_datapack_name_gives_its_body_part(string name, BodyPart expected) => BodyParts.FromName(name).Should().Be(expected);

    [Fact]
    public void An_unknown_name_gives_no_body_part() => BodyParts.FromName("tail").Should().BeNull();

    [Theory]
    [InlineData(BodyPart.RHand, 0x0080)]
    [InlineData(BodyPart.Chest, 0x0400)]
    [InlineData(BodyPart.LRHand, 0x4000)]
    [InlineData(BodyPart.Belt, 0x10000000)]
    public void The_masks_are_the_reference_s_masks_the_item_list_writes(BodyPart part, int mask) => ((int)part).Should().Be(mask);

    [Fact]
    public void A_pair_of_rings_or_earrings_takes_both_slots_the_right_one_first()
    {
        BodyPart.LRFinger.PaperdollSlots().Should().Equal(Paperdoll.Rfinger, Paperdoll.Lfinger);
        BodyPart.LREar.PaperdollSlots().Should().Equal(Paperdoll.Rear, Paperdoll.Lear);
    }

    [Fact]
    public void A_two_handed_weapon_takes_the_right_hand_and_the_full_armour_the_chest()
    {
        BodyPart.LRHand.PaperdollSlots().Should().Equal(Paperdoll.RightHand);
        BodyPart.FullArmor.PaperdollSlots().Should().Equal(Paperdoll.Chest);
        BodyPart.AllDress.PaperdollSlots().Should().Equal(Paperdoll.Chest);
    }

    [Fact]
    public void A_part_that_is_worn_nowhere_takes_no_slot() => BodyPart.None.PaperdollSlots().Should().BeEmpty();
}
