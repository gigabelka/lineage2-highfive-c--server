using FluentAssertions;
using L2.GameServer.Skills.Targets;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills.Targets;

public sealed class SingleAndSummonTargetTests
{
    private readonly TargetWorld _world = new();

    [Fact]
    public void Self_reaches_the_caster_only()
    {
        var caster = _world.Player("Caster");
        var other = _world.Player("Other", x: 100);

        TargetWorld.Skill(1, "SELF").GetTargetList(caster, onlyFirst: false, target: other).ShouldReachExactly(caster);
    }

    [Fact]
    public void One_reaches_the_living_target_and_a_harmful_skill_does_not_reach_the_caster_itself()
    {
        var caster = _world.Player("Caster");
        var target = _world.Player("Target", x: 100);
        var fallen = _world.Player("Fallen", x: 100);
        fallen.Die();
        var harmful = TargetWorld.Skill(1, "ONE", ("effectPoint", "-10"));
        var helpful = TargetWorld.Skill(2, "ONE", ("effectPoint", "10"));

        harmful.GetTargetList(caster, onlyFirst: false, target: target).ShouldReachExactly(target);
        harmful.GetTargetList(caster, onlyFirst: false, target: fallen).Should().BeEmpty("the target is dead");
        harmful.GetTargetList(caster, onlyFirst: false, target: caster).Should().BeEmpty("the caster is its own target");
        helpful.GetTargetList(caster, onlyFirst: false, target: caster).ShouldReachExactly(caster);
    }

    [Fact]
    public void Flag_pole_reaches_the_named_target_for_a_player_and_nothing_for_a_monster()
    {
        var player = _world.Player("Player");
        var monster = _world.Monster(0, 0);
        var skill = TargetWorld.Skill(1, "FLAGPOLE");

        skill.GetTargetList(player, onlyFirst: false, target: monster).ShouldReachExactly(monster);
        skill.GetTargetList(monster, onlyFirst: false, target: player).Should().BeEmpty("only a player may use a flag");
    }

    [Fact]
    public void Holy_and_unlockable_reach_nothing_because_the_port_has_no_artefacts_doors_or_chests()
    {
        var caster = _world.Player("Caster");
        var monster = _world.Monster(0, 0);

        TargetWorld.Skill(1, "HOLY").GetTargetList(caster, onlyFirst: false, target: monster).Should().BeEmpty();
        TargetWorld.Skill(2, "UNLOCKABLE").GetTargetList(caster, onlyFirst: false, target: monster).Should().BeEmpty();
    }

    [Fact]
    public void Pet_reaches_the_pet_of_the_caster_and_nothing_when_it_has_none_or_a_servitor()
    {
        var owner = _world.Player("Owner");
        var skill = TargetWorld.Skill(1, "PET");

        skill.GetTargetList(owner, onlyFirst: false, target: null).Should().BeEmpty("no summon");
        _world.ServitorOf(owner);
        skill.GetTargetList(owner, onlyFirst: false, target: null).Should().BeEmpty("a servitor is not a pet");
        var pet = _world.PetOf(owner);
        skill.GetTargetList(owner, onlyFirst: false, target: null).ShouldReachExactly(pet);
    }

    [Fact]
    public void Servitor_reaches_the_servitor_of_the_caster_only()
    {
        var owner = _world.Player("Owner");
        var skill = TargetWorld.Skill(1, "SERVITOR");
        var servitor = _world.ServitorOf(owner);

        skill.GetTargetList(owner, onlyFirst: false, target: null).ShouldReachExactly(servitor);
    }

    [Fact]
    public void Summon_reaches_the_summon_of_the_caster_whichever_kind_it_is()
    {
        var owner = _world.Player("Owner");
        var skill = TargetWorld.Skill(1, "SUMMON");
        var pet = _world.PetOf(owner);

        skill.GetTargetList(owner, onlyFirst: false, target: null).ShouldReachExactly(pet);
    }

    [Fact]
    public void Owner_pet_reaches_the_living_owner_of_a_summon_that_casts()
    {
        var owner = _world.Player("Owner");
        var servitor = _world.ServitorOf(owner);
        var skill = TargetWorld.Skill(1, "OWNER_PET");

        skill.GetTargetList(servitor, onlyFirst: false, target: null).ShouldReachExactly(owner);
        owner.Die();
        skill.GetTargetList(servitor, onlyFirst: false, target: null).Should().BeEmpty("the owner is dead");
        skill.GetTargetList(owner, onlyFirst: false, target: null).Should().BeEmpty("a player is not a summon");
    }

    [Fact]
    public void Enemy_summon_reaches_the_summon_of_a_player_with_karma_and_not_the_caster_s_own()
    {
        var caster = _world.Player("Caster");
        var evil = _world.Player("Evil", karma: 5);
        var evilServitor = _world.ServitorOf(evil);
        var peaceful = _world.Player("Peaceful");
        var peacefulServitor = _world.ServitorOf(peaceful);
        var ownServitor = _world.ServitorOf(caster, x: 100);
        var skill = TargetWorld.Skill(1, "ENEMY_SUMMON");

        skill.GetTargetList(caster, onlyFirst: false, target: evilServitor).ShouldReachExactly(evilServitor);
        skill.GetTargetList(caster, onlyFirst: false, target: peacefulServitor).Should().BeEmpty("its owner has no karma");
        skill.GetTargetList(caster, onlyFirst: false, target: ownServitor).Should().BeEmpty("the caster's own summon");
    }

    [Fact]
    public void Area_summon_reaches_the_monsters_and_the_players_around_the_servitor_and_only_the_servitor_when_asked_for_the_first()
    {
        var owner = _world.Player("Owner");
        var servitor = _world.ServitorOf(owner);
        var monster = _world.Monster(100, 0);
        _world.Player("Peaceful", x: 0, y: 50);
        var evil = _world.Player("Evil", x: 0, y: 60, karma: 5);
        var skill = TargetWorld.Skill(1, "AREA_SUMMON", ("affectRange", "300"), ("effectPoint", "-10"));

        skill.GetTargetList(owner, onlyFirst: false, target: null).ShouldReachExactly(monster, evil);
        skill.GetTargetList(owner, onlyFirst: true, target: null).ShouldReachExactly(servitor);
    }
}
