using FluentAssertions;
using L2.GameServer.Skills.Targets;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills.Targets;

public sealed class ClanAndCorpseTargetTests
{
    private readonly TargetWorld _world = new();

    [Fact]
    public void Clan_reaches_the_caster_and_its_clan_mates_in_range_with_their_summons_and_not_an_outsider()
    {
        var caster = _world.Player("Caster", clanId: 7);
        var clanMate = _world.Player("ClanMate", x: 100, clanId: 7);
        var mateSummon = _world.ServitorOf(clanMate, x: 100);
        _world.Player("Outsider", x: 100, clanId: 8);
        var skill = TargetWorld.Skill(1, "CLAN", ("affectRange", "500"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(caster, clanMate, mateSummon);
    }

    [Fact]
    public void Clan_of_a_player_with_no_clan_is_the_player_alone()
    {
        var caster = _world.Player("Caster");
        _world.Player("Neighbour", x: 100, clanId: 7);

        TargetWorld.Skill(1, "CLAN", ("affectRange", "500")).GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(caster);
    }

    [Fact]
    public void Clan_of_a_monster_reaches_the_monster_and_the_monsters_of_its_clans_within_its_cast_range()
    {
        var monster = _world.Monster(0, 0, "ORC");
        var ally = _world.Monster(100, 0, "ORC");
        _world.Monster(100, 0, "PIG");
        _world.Monster(5000, 0, "ORC");
        var skill = TargetWorld.Skill(1, "CLAN", ("castRange", "1000"));

        skill.GetTargetList(monster, onlyFirst: false, target: null).ShouldReachExactly(monster, ally);
    }

    [Fact]
    public void Clan_member_of_a_monster_reaches_the_first_monster_of_its_clans_in_range_and_the_monster_itself_when_there_is_none()
    {
        var monster = _world.Monster(0, 0, "ORC");
        var ally = _world.Monster(100, 0, "ORC");
        var skill = TargetWorld.Skill(1, "CLAN_MEMBER", ("castRange", "1000"));

        skill.GetTargetList(monster, onlyFirst: false, target: null).ShouldReachExactly(ally);

        var lonely = _world.Monster(9000, 0, "ORC");
        skill.GetTargetList(lonely, onlyFirst: false, target: null).ShouldReachExactly(lonely);
        skill.GetTargetList(_world.Player("Caster"), onlyFirst: false, target: null).Should().BeEmpty("a player is not a monster");
    }

    [Fact]
    public void Corpse_clan_reaches_the_dead_clan_mates_in_range_and_not_the_living()
    {
        var caster = _world.Player("Caster", clanId: 7);
        var dead = _world.Player("Dead", x: 100, clanId: 7);
        dead.Die();
        _world.Player("Alive", x: 100, clanId: 7);
        var outsider = _world.Player("Outsider", x: 100, clanId: 8);
        outsider.Die();

        TargetWorld.Skill(1, "CORPSE_CLAN", ("affectRange", "500")).GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(dead);
    }

    [Fact]
    public void Corpse_mob_reaches_a_dead_monster_and_nothing_alive_or_a_player()
    {
        var caster = _world.Player("Caster");
        var corpse = _world.Monster(100, 0);
        corpse.Die();
        var living = _world.Monster(100, 0);
        var skill = TargetWorld.Skill(1, "CORPSE_MOB");

        skill.GetTargetList(caster, onlyFirst: false, target: corpse).ShouldReachExactly(corpse);
        skill.GetTargetList(caster, onlyFirst: false, target: living).Should().BeEmpty("the monster is alive");
        skill.GetTargetList(caster, onlyFirst: false, target: caster).Should().BeEmpty("a player is not a corpse of a monster");
    }

    [Fact]
    public void Aura_corpse_mob_reaches_the_dead_monsters_within_the_affect_range()
    {
        var caster = _world.Player("Caster");
        var corpse = _world.Monster(100, 0);
        corpse.Die();
        _world.Monster(100, 0);
        var skill = TargetWorld.Skill(1, "AURA_CORPSE_MOB", ("affectRange", "300"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(corpse);
    }

    [Fact]
    public void Area_corpse_mob_reaches_the_corpse_and_the_creatures_around_the_corpse_that_the_skill_may_reach()
    {
        var caster = _world.Player("Caster", x: 1000);
        var corpse = _world.Monster(0, 0);
        corpse.Die();
        var helper = _world.Player("Helper", x: 100);
        _world.Player("Far", x: 2000);
        var skill = TargetWorld.Skill(1, "AREA_CORPSE_MOB", ("affectRange", "300"), ("effectPoint", "10"));

        skill.GetTargetList(caster, onlyFirst: false, target: corpse).ShouldReachExactly(corpse, helper);
    }

    [Fact]
    public void Pc_body_reaches_a_dead_player_for_a_player_caster_and_nothing_else()
    {
        var caster = _world.Player("Caster");
        var fallen = _world.Player("Fallen", x: 100);
        fallen.Die();
        var living = _world.Player("Living", x: 100);
        var skill = TargetWorld.Skill(1, "PC_BODY");

        skill.GetTargetList(caster, onlyFirst: false, target: fallen).ShouldReachExactly(fallen);
        skill.GetTargetList(caster, onlyFirst: false, target: living).Should().BeEmpty("the player is alive");
        skill.GetTargetList(_world.Monster(0, 0), onlyFirst: false, target: fallen).Should().BeEmpty("only a player may resurrect");
    }
}
