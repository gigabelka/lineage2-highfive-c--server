using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Documents;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills;

/// <summary>
/// The conditions the first effect wave evaluates: the resurrection and the summon of a character, the race of a monster, the weapon of a monster, the
/// weapon and armour a character wears, and the boolean trees over them. A check the port does not evaluate throws, and a name the registry does not know is refused.
/// </summary>
public sealed class SkillConditionTests
{
    private readonly TargetWorld _world = new();

    private static ConditionCheck Check(ConditionScope scope, string name, string value = "true") => new(scope, name, value);

    [Fact]
    public void A_resurrection_check_holds_for_a_dead_character_when_the_datapack_asks_for_one()
    {
        var caster = _world.Player("Caster");
        var dead = _world.Player("Dead", x: 50);
        dead.Die();
        var skill = TargetWorld.Skill(1, "PC_BODY");

        SkillConditions.Check(Check(ConditionScope.Player, "canResurrect"), caster, dead, skill).Should().BeTrue();
        SkillConditions.Check(Check(ConditionScope.Player, "canResurrect", "false"), caster, dead, skill).Should().BeFalse();
    }

    [Fact]
    public void A_living_character_cannot_be_resurrected()
    {
        var caster = _world.Player("Caster");
        var alive = _world.Player("Alive", x: 50);
        var skill = TargetWorld.Skill(1, "PC_BODY");

        SkillConditions.Check(Check(ConditionScope.Player, "canResurrect"), caster, alive, skill).Should().BeFalse();
        SkillConditions.Check(Check(ConditionScope.Player, "canResurrect", "false"), caster, alive, skill).Should().BeTrue();
    }

    [Fact]
    public void A_resurrection_check_of_a_skill_with_an_area_holds_without_a_target()
    {
        var caster = _world.Player("Caster");
        var skill = TargetWorld.Skill(1, "AREA", ("affectRange", "500"));

        SkillConditions.Check(Check(ConditionScope.Player, "canResurrect"), caster, effected: null, skill).Should().BeTrue();
    }

    [Fact]
    public void A_character_with_no_summon_can_summon()
    {
        var caster = _world.Player("Caster");
        var skill = TargetWorld.Skill(1, "SELF");

        SkillConditions.Check(Check(ConditionScope.Player, "canSummon"), caster, caster, skill).Should().BeTrue();
    }

    [Fact]
    public void A_character_with_a_summon_out_cannot_summon()
    {
        var caster = _world.Player("Caster");
        _world.ServitorOf(caster);
        var skill = TargetWorld.Skill(1, "SELF");

        SkillConditions.Check(Check(ConditionScope.Player, "canSummon"), caster, caster, skill).Should().BeFalse();
    }

    [Fact]
    public void A_target_race_check_reads_the_race_of_the_monster_template()
    {
        var caster = _world.Player("Caster");
        var undead = new TestMonster(_world.Registry, WorldFixture.NextObjectId(), NpcFixtures.TemplateOfRace(20583, "UNDEAD"));
        undead.SpawnMe(0, 0, 0);
        var skill = TargetWorld.Skill(1, "ONE");

        SkillConditions.Check(Check(ConditionScope.Target, "race", "UNDEAD"), caster, undead, skill).Should().BeTrue();
        SkillConditions.Check(Check(ConditionScope.Target, "race", "BEAST"), caster, undead, skill).Should().BeFalse();
    }

    [Fact]
    public void A_monster_without_a_race_element_is_of_the_race_none()
    {
        var caster = _world.Player("Caster");
        var monster = _world.Monster(0, 0);
        var skill = TargetWorld.Skill(1, "ONE");

        SkillConditions.Check(Check(ConditionScope.Target, "race", "NONE"), caster, monster, skill).Should().BeTrue();
    }

    [Fact]
    public void A_using_check_of_a_monster_reads_its_attack_type()
    {
        var monster = _world.Monster(0, 0);
        var caster = _world.Player("Caster");
        var skill = TargetWorld.Skill(1, "ONE");

        // The test template attacks with a sword.
        SkillConditions.Check(Check(ConditionScope.Using, "kind", "SWORD,BLUNT"), monster, caster, skill).Should().BeTrue();
        SkillConditions.Check(Check(ConditionScope.Using, "kind", "DAGGER"), monster, caster, skill).Should().BeFalse();
        SkillConditions.Check(Check(ConditionScope.Using, "kind", "SHIELD"), monster, caster, skill).Should().BeFalse("a monster wears no shield");
    }

    [Fact]
    public void A_using_check_of_a_character_reads_the_weapon_and_the_shield_it_wears()
    {
        var sword = Worn(new ItemTemplate(9001, "Test sword", ItemKind.Weapon, BodyPart.RHand, WeaponType: WeaponType.Sword), Paperdoll.RightHand);
        var shield = Worn(new ItemTemplate(9002, "Test shield", ItemKind.Armor, BodyPart.LHand, ArmorType: ArmorType.Shield), Paperdoll.LeftHand);
        var fighter = PlayerFixtures.CreateWearing(_world.Registry, WorldFixture.NextObjectId(), "Fighter", sword, shield);
        var target = _world.Monster(0, 0);
        var skill = TargetWorld.Skill(1, "ONE");

        SkillConditions.Check(Check(ConditionScope.Using, "kind", "SWORD,BLUNT"), fighter, target, skill).Should().BeTrue("the sword is a sword");
        SkillConditions.Check(Check(ConditionScope.Using, "kind", "DAGGER"), fighter, target, skill).Should().BeFalse("the sword is not a dagger");
        SkillConditions.Check(Check(ConditionScope.Using, "kind", "SHIELD"), fighter, target, skill).Should().BeTrue("the shield is worn");
    }

    [Fact]
    public void A_using_check_of_a_character_with_no_weapon_holds_for_no_weapon_class()
    {
        var bare = PlayerFixtures.CreateWearing(_world.Registry, WorldFixture.NextObjectId(), "Bare");
        var target = _world.Monster(0, 0);
        var skill = TargetWorld.Skill(1, "ONE");

        SkillConditions.Check(Check(ConditionScope.Using, "kind", "SWORD"), bare, target, skill).Should().BeFalse();
        SkillConditions.Check(Check(ConditionScope.Using, "kind", "SHIELD"), bare, target, skill).Should().BeFalse("nothing is worn in the left hand");
    }

    [Fact]
    public void A_using_armour_check_of_a_character_reads_its_chest_and_legs_as_the_reference_does()
    {
        var target = _world.Monster(0, 0);
        var skill = TargetWorld.Skill(1, "ONE");
        bool Holds(string kinds, Creature wearer) => SkillConditions.Check(Check(ConditionScope.Using, "kind", kinds), wearer, target, skill);

        var lightChest = Worn(new ItemTemplate(9003, "Test light chest", ItemKind.Armor, BodyPart.Chest, ArmorType: ArmorType.Light), Paperdoll.Chest);
        var lightLegs = Worn(new ItemTemplate(9004, "Test light legs", ItemKind.Armor, BodyPart.Legs, ArmorType: ArmorType.Light), Paperdoll.Legs);
        var heavyLegs = Worn(new ItemTemplate(9005, "Test heavy legs", ItemKind.Armor, BodyPart.Legs, ArmorType: ArmorType.Heavy), Paperdoll.Legs);
        var heavyFull = Worn(new ItemTemplate(9006, "Test heavy full armour", ItemKind.Armor, BodyPart.FullArmor, ArmorType: ArmorType.Heavy), Paperdoll.Chest);
        var matched = PlayerFixtures.CreateWearing(_world.Registry, WorldFixture.NextObjectId(), "Matched", lightChest, lightLegs);
        var mixed = PlayerFixtures.CreateWearing(_world.Registry, WorldFixture.NextObjectId(), "Mixed", lightChest, heavyLegs);
        var full = PlayerFixtures.CreateWearing(_world.Registry, WorldFixture.NextObjectId(), "Full", heavyFull);
        var naked = PlayerFixtures.CreateWearing(_world.Registry, WorldFixture.NextObjectId(), "Naked");

        Holds("LIGHT", matched).Should().BeTrue("the chest and the legs are the same class");
        Holds("HEAVY", mixed).Should().BeFalse("the chest and the legs differ, so only NONE holds");
        Holds("LIGHT,HEAVY", mixed).Should().BeFalse("the same rule holds for both names");
        Holds("HEAVY", full).Should().BeTrue("a full armour is read as the chest");
        Holds("LIGHT", full).Should().BeFalse();
        Holds("LIGHT", naked).Should().BeFalse("nothing is worn");
        Holds("LIGHT,NONE", naked).Should().BeTrue("with nothing worn, NONE holds");
    }

    private static ItemInstance Worn(ItemTemplate template, int slot) =>
        new(WorldFixture.NextObjectId(), template, 1, 0, ItemLocation.Paperdoll, slot);

    [Fact]
    public void The_trees_hold_as_the_datapack_writes_them()
    {
        var caster = _world.Player("Caster");
        var undead = new TestMonster(_world.Registry, WorldFixture.NextObjectId(), NpcFixtures.TemplateOfRace(20583, "UNDEAD"));
        undead.SpawnMe(0, 0, 0);
        var skill = TargetWorld.Skill(1, "ONE");
        var race = new ConditionCheck(ConditionScope.Target, "race", "UNDEAD");
        var beast = new ConditionCheck(ConditionScope.Target, "race", "BEAST");

        SkillConditions.Check(new ConditionAll([race, new ConditionNot(beast)]), caster, undead, skill).Should().BeTrue("both hold");
        SkillConditions.Check(new ConditionAny([beast, race]), caster, undead, skill).Should().BeTrue("one holds");
        SkillConditions.Check(new ConditionAll([race, beast]), caster, undead, skill).Should().BeFalse("one fails");
        SkillConditions.Check(new ConditionNot(race), caster, undead, skill).Should().BeFalse("the race holds");
    }

    [Fact]
    public void The_level_and_range_checks_read_the_caster_and_the_target()
    {
        var caster = _world.Player("Caster");
        caster.RaiseTo(20, 0);
        var target = _world.Player("Target", x: 50);
        target.RaiseTo(30, 0);
        var skill = TargetWorld.Skill(1, "SELF");

        SkillConditions.Check(Check(ConditionScope.Player, "level", "20"), caster, target, skill).Should().BeTrue();
        SkillConditions.Check(Check(ConditionScope.Player, "level", "21"), caster, target, skill).Should().BeFalse();
        SkillConditions.Check(Check(ConditionScope.Player, "levelrange", "21;40"), caster, target, skill).Should().BeFalse();
        SkillConditions.Check(Check(ConditionScope.Target, "levelrange", "21;40"), caster, target, skill).Should().BeTrue();
    }

    [Fact]
    public void The_class_and_the_state_the_port_lacks_are_read_as_the_reference_reads_them()
    {
        var caster = _world.Player("Caster", classId: 0);
        var skill = TargetWorld.Skill(1, "SELF");

        SkillConditions.Check(Check(ConditionScope.Player, "class_id_restriction", "0,1"), caster, caster, skill).Should().BeTrue();
        SkillConditions.Check(Check(ConditionScope.Player, "class_id_restriction", "3,4"), caster, caster, skill).Should().BeFalse();
        SkillConditions.Check(Check(ConditionScope.Player, "flymounted", "false"), caster, caster, skill).Should().BeTrue("nothing flies in the port");
        SkillConditions.Check(Check(ConditionScope.Player, "castle", "0"), caster, caster, skill).Should().BeTrue("no clan means no castle");
        SkillConditions.Check(Check(ConditionScope.Player, "categorytype", "FIGHTER_GROUP"), caster, caster, skill).Should().BeFalse("this world has no category data");
    }

    [Fact]
    public void A_check_the_port_does_not_evaluate_throws_rather_than_passing()
    {
        var caster = _world.Player("Caster");
        var skill = TargetWorld.Skill(1, "SELF");

        var act = () => SkillConditions.Check(Check(ConditionScope.Player, "checkabnormal", "STUN"), caster, caster, skill);

        act.Should().Throw<NotSupportedException>().WithMessage("*checkabnormal*");
    }

    [Fact]
    public void A_name_the_registry_does_not_know_is_refused_as_invalid_data()
    {
        var caster = _world.Player("Caster");
        var skill = TargetWorld.Skill(1, "SELF");

        var act = () => SkillConditions.Check(Check(ConditionScope.Player, "notACondition"), caster, caster, skill);

        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void A_skill_level_with_a_precondition_checks_it_for_its_caster_and_target()
    {
        var caster = _world.Player("Caster");
        var undead = new TestMonster(_world.Registry, WorldFixture.NextObjectId(), NpcFixtures.TemplateOfRace(20583, "UNDEAD"));
        undead.SpawnMe(0, 0, 0);
        var block = new ConditionBlock(new ConditionCheck(ConditionScope.Target, "race", "UNDEAD"), Message: null, MessageId: null, AddName: false);
        var skill = SkillFixtures.Make(SkillFixtures.Level(1, 1, SkillFixtures.Values(("targetType", "ONE")), conditions: [block]));

        skill.CheckConditions(caster, undead).Should().BeTrue();
        skill.CheckConditions(caster, _world.Monster(0, 0)).Should().BeFalse("the monster is not undead");
    }
}
