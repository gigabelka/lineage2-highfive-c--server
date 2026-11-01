using FluentAssertions;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Skills.Targets;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Skills.Targets;

public sealed class AreaTargetTests
{
    private readonly TargetWorld _world = new();

    [Fact]
    public void Area_around_a_target_reaches_the_target_and_the_creatures_around_it_that_a_harmful_skill_may_reach()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(500, 0);
        var monsterNear = _world.Monster(550, 0);
        var evil = _world.Player("Evil", x: 600, karma: 5);
        _world.Player("Peaceful", x: 520);
        _world.Monster(1500, 0);
        var skill = TargetWorld.Skill(1, "AREA", ("castRange", "1000"), ("affectRange", "300"), ("effectPoint", "-10"));

        skill.GetTargetList(caster, onlyFirst: false, target: target).ShouldReachExactly(target, monsterNear, evil);
        skill.GetTargetList(caster, onlyFirst: true, target: target).ShouldReachExactly(target);
    }

    [Fact]
    public void Area_with_no_cast_range_is_centred_on_the_caster_and_still_needs_a_target()
    {
        var caster = _world.Player("Caster");
        var near = _world.Monster(100, 0);
        _world.Monster(1000, 0);
        var skill = TargetWorld.Skill(1, "AREA", ("affectRange", "300"), ("effectPoint", "-10"));

        skill.GetTargetList(caster, onlyFirst: false, target: near).ShouldReachExactly(near);
        skill.GetTargetList(caster, onlyFirst: false, target: null).Should().BeEmpty("the area needs a target even on the caster");
    }

    [Fact]
    public void Area_friendly_reaches_the_party_and_the_players_with_no_karma_around_the_target_and_not_a_monster_or_a_player_with_karma()
    {
        var caster = _world.Player("Caster");
        var mate = _world.Player("Mate", x: 500);
        var friend = _world.Player("Friend", x: 600);
        _world.Party(caster, mate, friend);
        var stranger = _world.Player("Stranger", x: 550);
        _world.Player("Evil", x: 520, karma: 5);
        _world.Monster(530, 0);
        var skill = TargetWorld.Skill(1, "AREA_FRIENDLY", ("castRange", "1000"), ("affectRange", "500"), ("effectPoint", "10"));

        skill.GetTargetList(caster, onlyFirst: false, target: mate).ShouldReachExactly(mate, friend, stranger);
    }

    [Fact]
    public void Aura_reaches_the_creatures_around_the_caster_that_a_harmful_skill_may_hit()
    {
        var caster = _world.Player("Caster");
        var monster = _world.Monster(100, 0);
        var evil = _world.Player("Evil", x: 50, y: 50, karma: 5);
        _world.Player("Peaceful", x: 100);
        var skill = TargetWorld.Skill(1, "AURA", ("affectRange", "300"), ("effectPoint", "-10"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(monster, evil);
    }

    [Fact]
    public void A_helpful_aura_of_a_player_reaches_the_players_around_and_not_a_monster()
    {
        var caster = _world.Player("Caster");
        _world.Monster(100, 0);
        var peaceful = _world.Player("Peaceful", x: 100);
        var skill = TargetWorld.Skill(1, "AURA", ("affectRange", "300"), ("effectPoint", "10"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(peaceful);
    }

    [Fact]
    public void Aura_friendly_reaches_the_party_and_the_players_with_no_karma_around_the_caster_and_not_a_monster_or_a_player_with_karma()
    {
        var caster = _world.Player("Caster");
        var mate = _world.Player("Mate", x: 100);
        _world.Party(caster, mate);
        var stranger = _world.Player("Stranger", x: 100);
        _world.Player("Evil", x: 100, karma: 5);
        _world.Monster(100, 0);
        var skill = TargetWorld.Skill(1, "AURA_FRIENDLY", ("affectRange", "300"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(mate, stranger);
    }

    [Fact]
    public void Behind_aura_reaches_only_the_creatures_behind_the_caster_which_faces_east()
    {
        var caster = _world.Player("Caster");
        var behind = _world.Monster(-100, 0);
        _world.Monster(100, 0);
        var skill = TargetWorld.Skill(1, "BEHIND_AURA", ("affectRange", "300"), ("effectPoint", "-10"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(behind);
    }

    [Fact]
    public void Front_aura_reaches_only_the_creatures_in_front_of_the_caster()
    {
        var caster = _world.Player("Caster");
        var front = _world.Monster(100, 0);
        _world.Monster(-100, 0);
        var skill = TargetWorld.Skill(1, "FRONT_AURA", ("affectRange", "300"), ("effectPoint", "-10"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(front);
    }

    [Fact]
    public void Behind_area_reaches_the_target_and_the_creatures_behind_the_caster_in_its_range()
    {
        var caster = _world.Player("Caster");
        var behind = _world.Monster(-100, 0);
        _world.Monster(100, 0);
        var skill = TargetWorld.Skill(1, "BEHIND_AREA", ("affectRange", "300"), ("effectPoint", "-10"));

        skill.GetTargetList(caster, onlyFirst: false, target: behind).ShouldReachExactly(behind);
    }

    [Fact]
    public void Front_area_turns_the_caster_to_face_its_target_and_reaches_the_target()
    {
        var caster = _world.Player("Caster");
        var target = _world.Monster(0, 100);
        var skill = TargetWorld.Skill(1, "FRONT_AREA", ("castRange", "1000"), ("affectRange", "300"), ("effectPoint", "-10"));

        skill.GetTargetList(caster, onlyFirst: false, target: target).ShouldReachExactly(target);
        caster.Heading.Should().Be(Geometry.HeadingFrom(0, 0, 0, 100), "the caster faces the origin of its area");
    }

    [Fact]
    public void Ground_reaches_the_creatures_inside_the_radius_of_the_point_and_a_summon_npc_with_none_reaches_the_caster()
    {
        var caster = _world.Player("Caster");
        var near = _world.Monster(100, 0);
        _world.Monster(1000, 0);
        var skill = TargetWorld.Skill(1, "GROUND", ("affectRange", "200"), ("effectPoint", "-10"));
        var handler = TargetHandlers.Find(TargetType.Ground)!;

        handler.GetTargetList(new SkillTargetRequest(skill, caster, false, null, new Location(100, 0, 0))).ShouldReachExactly(near);

        var summon = SkillFixtures.Make(SkillFixtures.Level(
            2,
            values: SkillFixtures.Values(("targetType", "GROUND"), ("affectRange", "200")),
            effects: SkillFixtures.Scoped(EffectScope.General, SkillFixtures.Effect("SummonNpc"))));
        handler.GetTargetList(new SkillTargetRequest(summon, caster, false, null, new Location(5000, 0, 0))).ShouldReachExactly(caster);
    }

    [Fact]
    public void Ground_needs_the_point_the_skill_is_cast_at()
    {
        var caster = _world.Player("Caster");
        var skill = TargetWorld.Skill(1, "GROUND", ("affectRange", "200"));
        var handler = TargetHandlers.Find(TargetType.Ground)!;

        var reach = () => handler.GetTargetList(new SkillTargetRequest(skill, caster, false, null));

        reach.Should().Throw<ArgumentException>();
    }
}
