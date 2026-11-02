using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// What a complete armour set does to the character that wears it: the attribute bonuses of its elements, its ordinary skills, its shield skills while the
/// shield is worn, and its enchant skills while every part it names is at +6. The set of heavy dark crystal armour of the datapack is the example.
/// </summary>
public sealed class ArmorSetBonusTests
{
    private const int Chest = 365;
    private const int Legs = 388;
    private const int Head = 512;
    private const int Gloves = 5765;
    private const int Feet = 5777;
    private const int Shield = 641;
    private const int SetSkill = 3006;
    private const int SetSkill2 = 3530;
    private const int ShieldSkill = 3550;
    private const int Enchant6Skill = 3620;

    private static readonly ArmorSetRules HeavyDarkCrystal = ArmorSetRules.From(new ArmorSet(39, XElement.Parse("""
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
            <enchant6skill id="3620" level="1" />
            <str val="-2" />
            <con val="2" />
        </set>
        """)));

    private readonly WorldFixture _fixture = WorldFixture.Create(skillTable: SkillTable());

    [Fact]
    public void The_attribute_bonus_of_a_complete_set_applies_and_comes_off_with_the_chest()
    {
        var chest = Worn(Chest, Paperdoll.Chest);
        var player = Wearer(chest, Worn(Legs, Paperdoll.Legs), Worn(Head, Paperdoll.Head), Worn(Gloves, Paperdoll.Gloves), Worn(Feet, Paperdoll.Feet));

        player.Strength.Should().Be(38, "the set takes two from the strength of 40");
        player.Constitution.Should().Be(35, "the set adds two to the constitution of 33");

        player.Inventory.Unequip(chest);

        player.Strength.Should().Be(40, "the set is no longer complete");
        player.Constitution.Should().Be(33);
    }

    [Fact]
    public void An_incomplete_set_gives_no_attribute_bonus()
    {
        var player = Wearer(Worn(Chest, Paperdoll.Chest), Worn(Legs, Paperdoll.Legs), Worn(Head, Paperdoll.Head), Worn(Gloves, Paperdoll.Gloves));

        player.Strength.Should().Be(40);
        player.Constitution.Should().Be(33);
    }

    [Fact]
    public void A_complete_set_gives_its_skills_without_its_shield()
    {
        var player = Wearer(Worn(Chest, Paperdoll.Chest), Worn(Legs, Paperdoll.Legs), Worn(Head, Paperdoll.Head), Worn(Gloves, Paperdoll.Gloves),
            Worn(Feet, Paperdoll.Feet));

        PassiveIds(player).Should().Contain([SetSkill, SetSkill2]).And.NotContain(ShieldSkill);
    }

    [Fact]
    public void The_shield_skills_come_with_the_shield_and_go_with_it()
    {
        var shield = Worn(Shield, Paperdoll.LeftHand);
        var player = Wearer(Worn(Chest, Paperdoll.Chest), Worn(Legs, Paperdoll.Legs), Worn(Head, Paperdoll.Head), Worn(Gloves, Paperdoll.Gloves),
            Worn(Feet, Paperdoll.Feet), shield);

        PassiveIds(player).Should().Contain(ShieldSkill);

        player.Inventory.Unequip(shield);

        PassiveIds(player).Should().NotContain(ShieldSkill).And.Contain([SetSkill, SetSkill2]);
    }

    [Fact]
    public void The_enchant_skill_is_given_while_every_part_is_at_six_or_more()
    {
        var player = Wearer(Worn(Chest, Paperdoll.Chest, 6), Worn(Legs, Paperdoll.Legs, 6), Worn(Head, Paperdoll.Head, 7),
            Worn(Gloves, Paperdoll.Gloves, 8), Worn(Feet, Paperdoll.Feet, 6));

        PassiveIds(player).Should().Contain(Enchant6Skill);
    }

    [Fact]
    public void The_enchant_skill_is_withheld_when_a_part_is_below_six()
    {
        var player = Wearer(Worn(Chest, Paperdoll.Chest, 6), Worn(Legs, Paperdoll.Legs, 5), Worn(Head, Paperdoll.Head, 6),
            Worn(Gloves, Paperdoll.Gloves, 6), Worn(Feet, Paperdoll.Feet, 6));

        PassiveIds(player).Should().NotContain(Enchant6Skill).And.Contain([SetSkill, SetSkill2]);
    }

    [Fact]
    public void The_enchant_skill_goes_when_the_set_breaks_while_worn()
    {
        var feet = Worn(Feet, Paperdoll.Feet, 6);
        var player = Wearer(Worn(Chest, Paperdoll.Chest, 6), Worn(Legs, Paperdoll.Legs, 6), Worn(Head, Paperdoll.Head, 6),
            Worn(Gloves, Paperdoll.Gloves, 6), feet);

        PassiveIds(player).Should().Contain(Enchant6Skill);

        player.Inventory.Unequip(feet);

        PassiveIds(player).Should().NotContain(Enchant6Skill).And.NotContain(SetSkill);
    }

    private Player Wearer(params ItemInstance[] worn)
    {
        var inventory = new PlayerInventory(worn, WorldFixture.NextObjectId) { ArmorSets = [HeavyDarkCrystal] };
        return new Player(_fixture.Registry, CharacterRecords.Create(WorldFixture.NextObjectId(), "Wearer", account: "account"),
            PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, inventory);
    }

    private static int[] PassiveIds(Creature creature) => creature.Effects.Passives.Select(passive => passive.Skill.Id).ToArray();

    private static ItemInstance Worn(int itemId, int slot, int enchantLevel = 0) =>
        new(WorldFixture.NextObjectId(), new ItemTemplate(itemId, $"Piece {itemId}", ItemKind.Armor, BodyPart.Chest), 1, enchantLevel,
            ItemLocation.Paperdoll, slot);

    /// <summary>A table that gives the set's four skills as passives with no effects.</summary>
    private static SkillTable SkillTable()
    {
        var levels = new[] { SetSkill, SetSkill2, ShieldSkill, Enchant6Skill }
            .ToDictionary(id => (id, 1), id => SkillFixtures.Level(id, 1, SkillFixtures.Values(("operateType", "P"))));
        return new SkillTable((id, level) => levels.GetValueOrDefault((id, level)), TestSkills.Default, new DatapackEffectFactory());
    }
}
