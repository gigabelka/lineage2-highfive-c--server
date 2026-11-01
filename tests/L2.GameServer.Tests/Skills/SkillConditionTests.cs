using FluentAssertions;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills;

/// <summary>
/// The conditions the first effect wave evaluates: the resurrection and the summon of a character, the race of a monster, the weapon of a monster, and the
/// boolean trees over them. A check the port does not evaluate throws, and a name the registry does not know is refused.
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
    public void A_using_check_of_a_character_needs_its_item_templates_which_come_with_m9a()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 0);
        var skill = TargetWorld.Skill(1, "ONE");

        var act = () => SkillConditions.Check(Check(ConditionScope.Using, "kind", "SWORD"), caster, target, skill);

        act.Should().Throw<NotSupportedException>().WithMessage("*M9a*");
    }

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
    public void A_check_the_port_does_not_evaluate_throws_rather_than_passing()
    {
        var caster = _world.Player("Caster");
        var skill = TargetWorld.Skill(1, "SELF");

        var act = () => SkillConditions.Check(Check(ConditionScope.Player, "level", "40"), caster, caster, skill);

        act.Should().Throw<NotSupportedException>().WithMessage("*level*");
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
