using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The armour sets: a set is complete when each body part it names has one of its pieces worn, the shield is not a part of that check, and the set gives its
/// ordinary skills, its shield skills only while its shield is worn, and its enchant skills while every part it names is at +6 or more. The set's attribute
/// bonuses and its three kinds of skill are read from its element; the datapack's set of heavy dark crystal armour is the example.
/// </summary>
public sealed class ArmorSetRulesTests
{
    private static readonly int[] EveryPart = [365, 11407, 11417, 5765, 5777];
    private static readonly int[] WithoutShield = [365, 388, 512, 5765, 5777];
    private static readonly int[] WithoutFeet = [365, 388, 512, 5765];
    private static readonly int[] AnotherSet = [1146, 1147, 1148, 1149, 1150];
    private static readonly int[] ShieldAndAnother = [365, 388, 512, 5765, 5777, 641, 11416];

    private static readonly ArmorSetRules DarkCrystal = ArmorSetRules.From(new ArmorSet(39, XElement.Parse("""
        <set id="39">
            <chest id="365" />
            <legs id="388" />
            <legs id="11407" />
            <head id="512" />
            <head id="11417" />
            <gloves id="5765" />
            <feet id="5777" />
            <shield id="641" />
            <shield id="11416" />
            <skill id="3006" level="1" />
            <skill id="3530" level="1" />
            <shield_skill id="3550" level="1" />
            <enchant6skill id="3620" level="1" />
            <str val="-2" />
            <con val="2" />
        </set>
        """)));

    [Fact]
    public void A_set_is_complete_when_each_body_part_it_names_has_one_of_its_pieces_worn()
    {
        var worn = EveryPart.Select(Piece).ToList();

        DarkCrystal.IsComplete(worn).Should().BeTrue("every body part the set names has one of its pieces");
    }

    [Fact]
    public void The_shield_is_not_a_part_of_the_completeness_check()
    {
        var worn = WithoutShield.Select(Piece).ToList();

        DarkCrystal.IsComplete(worn).Should().BeTrue("the reference's containAll does not read the shield");
        DarkCrystal.IsShieldWorn(worn).Should().BeFalse();
    }

    [Fact]
    public void A_set_is_not_complete_when_a_body_part_it_names_is_missing()
    {
        var worn = WithoutFeet.Select(Piece).ToList();

        DarkCrystal.IsComplete(worn).Should().BeFalse("the feet are missing");
    }

    [Fact]
    public void A_piece_of_another_set_does_not_complete_it()
    {
        var worn = AnotherSet.Select(Piece).ToList();

        DarkCrystal.IsComplete(worn).Should().BeFalse("none of the chest, legs, head, gloves and feet pieces is one of the set's");
    }

    [Fact]
    public void The_shield_is_worn_when_one_of_its_item_ids_is()
    {
        var withShield = WithoutShield.Append(11416).Select(Piece).ToList();
        var withAnotherShield = ShieldAndAnother.Select(Piece).ToList();

        DarkCrystal.IsShieldWorn(withShield).Should().BeTrue("the second shield id of the set is worn");
        DarkCrystal.IsShieldWorn(withAnotherShield).Should().BeTrue();
        DarkCrystal.HasShieldPart.Should().BeTrue();
    }

    [Fact]
    public void The_set_gives_its_skills_its_shield_skills_and_its_enchant_skills()
    {
        DarkCrystal.Skills.Select(skill => skill.Id).Should().Equal(3006, 3530);
        DarkCrystal.ShieldSkills.Select(skill => skill.Id).Should().Equal(3550);
        DarkCrystal.Enchant6Skills.Select(skill => skill.Id).Should().Equal(3620);
    }

    [Fact]
    public void The_set_reads_the_attribute_bonuses_of_its_elements()
    {
        DarkCrystal.Bonus(BaseStat.Strength).Should().Be(-2);
        DarkCrystal.Bonus(BaseStat.Constitution).Should().Be(2);
        DarkCrystal.Bonus(BaseStat.Dexterity).Should().Be(0, "the set names no dexterity element");
        DarkCrystal.Bonuses.Should().HaveCount(2);
    }

    [Fact]
    public void Every_named_part_at_six_or_more_satisfies_the_enchant_check()
    {
        var worn = new[] { Worn(365, Paperdoll.Chest, 6), Worn(388, Paperdoll.Legs, 7), Worn(512, Paperdoll.Head, 6), Worn(5765, Paperdoll.Gloves, 8), Worn(5777, Paperdoll.Feet, 6) };

        DarkCrystal.IsEnchanted6(worn).Should().BeTrue();
    }

    [Fact]
    public void A_named_part_below_six_fails_the_enchant_check()
    {
        var worn = new[] { Worn(365, Paperdoll.Chest, 6), Worn(388, Paperdoll.Legs, 5), Worn(512, Paperdoll.Head, 6), Worn(5765, Paperdoll.Gloves, 6), Worn(5777, Paperdoll.Feet, 6) };

        DarkCrystal.IsEnchanted6(worn).Should().BeFalse("the legs are only at +5");
    }

    [Fact]
    public void The_enchant_check_needs_every_named_part_worn()
    {
        var worn = new[] { Worn(365, Paperdoll.Chest, 6), Worn(388, Paperdoll.Legs, 6) };

        DarkCrystal.IsEnchanted6(worn).Should().BeFalse("the head, gloves and feet are missing");
    }

    [Fact]
    public void The_enchant_check_does_not_read_the_shield()
    {
        var worn = new[]
        {
            Worn(365, Paperdoll.Chest, 6), Worn(388, Paperdoll.Legs, 6), Worn(512, Paperdoll.Head, 6), Worn(5765, Paperdoll.Gloves, 6),
            Worn(5777, Paperdoll.Feet, 6), Worn(641, Paperdoll.LeftHand, 0),
        };

        DarkCrystal.IsEnchanted6(worn).Should().BeTrue("the reference's isEnchanted6 does not read the shield");
    }

    [Fact]
    public void The_set_is_found_by_the_chest_it_names()
    {
        DarkCrystal.ContainsChest(365).Should().BeTrue();
        DarkCrystal.ContainsChest(1146).Should().BeFalse();
    }

    private static ItemTemplate Piece(int id) => new(id, $"Piece {id}", ItemKind.Armor, BodyPart.Chest);

    private static ItemInstance Worn(int id, int slot, int enchant) =>
        new(WorldFixture.NextObjectId(), Piece(id), 1, enchant, ItemLocation.Paperdoll, slot);
}
