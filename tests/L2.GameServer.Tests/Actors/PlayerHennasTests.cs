using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Actors;

/// <summary>
/// The hennas a character wears: the slots its class has, the first empty slot, the five-point cap of the six attributes, and the attribute function that
/// reads the worn hennas when the statistic is calculated.
/// </summary>
public sealed class PlayerHennasTests
{
    private readonly WorldFixture _fixture = WorldFixture.Create();

    [Fact]
    public void A_base_class_has_no_slot_a_first_profession_two_and_a_second_three()
    {
        Class(0).TotalHennaSlots.Should().Be(0, "the reference gives no slot to a base class");
        Class(1).TotalHennaSlots.Should().Be(2);
        Class(11).TotalHennaSlots.Should().Be(2);
        Class(2).TotalHennaSlots.Should().Be(3);
        Class(88).TotalHennaSlots.Should().Be(3);
    }

    [Fact]
    public void A_henna_takes_the_first_empty_slot_and_giving_it_up_returns_it()
    {
        var player = Class(1);
        var strength = Henna(1, strength: 1);
        var constitution = Henna(2, constitution: -3);

        player.AddHenna(strength).Should().BeTrue();
        player.AddHenna(constitution).Should().BeTrue();

        player.HennaSlots[0].Should().Be(strength);
        player.HennaSlots[1].Should().Be(constitution);
        player.EmptyHennaSlots.Should().Be(0);
        player.HennaInSlot(1).Should().Be(strength);
        player.HennaInSlot(3).Should().BeNull();
        player.HasHennas.Should().BeTrue();

        player.RemoveHenna(1).Should().Be(strength);
        player.HennaSlots[0].Should().BeNull();
        player.EmptyHennaSlots.Should().Be(1);
    }

    [Fact]
    public void An_attribute_stops_at_five_even_when_the_hennas_add_more()
    {
        var player = Class(2);
        player.AddHenna(Henna(1, strength: 5));
        player.AddHenna(Henna(2, strength: 3));

        player.HennaBonus(BaseStat.Strength).Should().Be(5, "the reference caps an attribute's henna bonus at five");

        player.AddHenna(Henna(3, constitution: -4));
        player.HennaBonus(BaseStat.Constitution).Should().Be(-4, "a negative bonus is not capped on the way down");
    }

    [Fact]
    public void The_attribute_function_reads_the_worn_hennas_when_the_statistic_is_calculated()
    {
        var player = Class(1);
        var before = player.Strength;

        player.AddHenna(Henna(1, strength: 1));

        player.Strength.Should().Be(before + 1);

        player.RemoveHenna(1);

        player.Strength.Should().Be(before, "the function reads the slots, so removing the henna takes the bonus away");
    }

    [Fact]
    public void The_slots_are_filled_from_the_store_and_a_slot_out_of_range_is_skipped()
    {
        var player = Class(1);
        var henna = Henna(4, dexterity: 2);

        player.RestoreHennas([(2, henna), (7, Henna(5, strength: 1))]);

        player.HennaSlots[1].Should().Be(henna);
        player.HennaSlots[0].Should().BeNull();
        player.EmptyHennaSlots.Should().Be(1);
    }

    private Player Class(int classId) =>
        new(
            _fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Symbol", classId: classId),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory([], () => WorldFixture.NextObjectId()));

    private static Henna Henna(int dyeId, int strength = 0, int constitution = 0, int dexterity = 0) =>
        new(
            dyeId,
            $"dye_{dyeId}",
            DyeItemId: 4445,
            DyeLevel: 28,
            Strength: strength,
            Constitution: constitution,
            Dexterity: dexterity,
            Intelligence: 0,
            Mentality: 0,
            Wittiness: 0,
            WearCount: 10,
            WearFee: 37_000,
            CancelCount: 5,
            CancelFee: 7_400,
            ClassIds: new HashSet<int> { 1, 2 });
}
