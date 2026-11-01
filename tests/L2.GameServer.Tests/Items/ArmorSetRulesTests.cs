using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Data;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The armour sets: a set is complete when each part it names has one of its pieces worn, and a set with a shield part needs the shield. The set's skills
/// are read from its element; the datapack's set of heavy dark crystal armour is the example.
/// </summary>
public sealed class ArmorSetRulesTests
{
    private static readonly ArmorSetRules DarkCrystal = ArmorSetRules.From(new ArmorSet(39, XElement.Parse("""
        <set id="39">
            <chest id="365" />
            <legs id="388" />
            <head id="512" />
            <gloves id="5765" />
            <feet id="5777" />
            <shield id="641" />
            <skill id="3006" level="1" />
            <skill id="3530" level="1" />
            <shield_skill id="3550" level="1" />
        </set>
        """)));

    [Fact]
    public void A_set_is_complete_when_each_part_it_names_has_one_of_its_pieces_worn()
    {
        var worn = new[] { Piece(365), Piece(388), Piece(512), Piece(5765), Piece(5777), Piece(641) };

        DarkCrystal.IsComplete(worn).Should().BeTrue();
    }

    [Fact]
    public void A_set_is_not_complete_when_a_part_it_names_is_missing()
    {
        var worn = new[] { Piece(365), Piece(388), Piece(512), Piece(5765), Piece(5777) };

        DarkCrystal.IsComplete(worn).Should().BeFalse("the shield the set names is not worn");
    }

    [Fact]
    public void A_piece_of_another_set_does_not_complete_it()
    {
        var worn = new[] { Piece(1146), Piece(1147), Piece(1148), Piece(1149), Piece(1150), Piece(641) };

        DarkCrystal.IsComplete(worn).Should().BeFalse("none of the chest, legs, head, gloves and feet pieces is one of the set's");
    }

    [Fact]
    public void The_set_gives_its_skills_and_the_shield_skills_when_it_has_a_shield_part()
    {
        DarkCrystal.Skills.Select(skill => skill.Id).Should().Equal(3006, 3530);
        DarkCrystal.ShieldSkills.Select(skill => skill.Id).Should().Equal(3550);
        DarkCrystal.HasShieldPart.Should().BeTrue();
    }

    private static ItemTemplate Piece(int id) => new(id, $"Piece {id}", ItemKind.Armor, BodyPart.Chest);
}
