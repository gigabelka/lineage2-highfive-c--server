using FluentAssertions;
using L2.GameServer.Skills.Targets;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills.Targets;

public sealed class TargetRulesTests
{
    private readonly TargetWorld _world = new();

    [Fact]
    public void A_summon_acts_for_its_owner_in_the_party_and_the_clan()
    {
        var owner = _world.Player("Owner", clanId: 7);
        var servitor = _world.ServitorOf(owner);
        _world.Party(owner);

        TargetRules.PlayerOf(servitor).Should().BeSameAs(owner);
        TargetRules.PartyOf(servitor).Should().BeSameAs(owner.Party);
        TargetRules.ClanIdOf(servitor).Should().Be(7);
    }

    [Fact]
    public void Objects_in_the_same_party_are_in_it_together_and_a_stranger_is_not()
    {
        var leader = _world.Player("Leader");
        var member = _world.Player("Member");
        var stranger = _world.Player("Stranger");
        _world.Party(leader, member);

        TargetRules.IsInPartyWith(leader, member).Should().BeTrue();
        TargetRules.IsInPartyWith(leader, stranger).Should().BeFalse();
        TargetRules.IsInPartyWith(stranger, stranger).Should().BeFalse("a player with no party is in none");
    }

    [Fact]
    public void Objects_with_the_same_clan_are_clan_mates_and_objects_with_no_clan_are_not()
    {
        var first = _world.Player("First", clanId: 7);
        var second = _world.Player("Second", clanId: 7);
        var outsider = _world.Player("Outsider", clanId: 8);
        var loner = _world.Player("Loner");
        var other = _world.Player("Other");

        TargetRules.IsInClanWith(first, second).Should().BeTrue();
        TargetRules.IsInClanWith(first, outsider).Should().BeFalse();
        TargetRules.IsInClanWith(loner, other).Should().BeFalse("two objects with no clan are not clan mates");
    }

    [Fact]
    public void AddCharacter_asks_for_the_death_state_and_the_radius()
    {
        var caster = _world.Player("Caster");
        var near = _world.Player("Near", x: 100);
        var far = _world.Player("Far", x: 5000);
        var fallen = _world.Player("Fallen", x: 100);
        fallen.Die();

        TargetRules.AddCharacter(caster, near, radius: 1500, isDead: false).Should().BeTrue();
        TargetRules.AddCharacter(caster, far, radius: 1500, isDead: false).Should().BeFalse("out of range");
        TargetRules.AddCharacter(caster, far, radius: 0, isDead: false).Should().BeTrue("a radius of zero is no radius");
        TargetRules.AddCharacter(caster, near, radius: 1500, isDead: true).Should().BeFalse("the target is alive");
        TargetRules.AddCharacter(caster, fallen, radius: 1500, isDead: true).Should().BeTrue();
    }

    [Fact]
    public void AddSummon_gives_the_owner_s_summon_only_when_it_is_in_range_and_the_owner_has_one()
    {
        var owner = _world.Player("Owner");
        var caster = _world.Player("Caster", x: 100);
        var servitor = _world.ServitorOf(owner, x: 100);

        TargetRules.AddSummon(caster, owner, radius: 1500, isDead: false).Should().BeSameAs(servitor);
        TargetRules.AddSummon(caster, _world.Player("Bare"), radius: 1500, isDead: false).Should().BeNull("a player with no summon has none to give");
    }

    [Fact]
    public void A_harmful_skill_reaches_a_player_only_through_karma()
    {
        var caster = _world.Player("Caster");
        var peaceful = _world.Player("Peaceful", x: 100);
        var evil = _world.Player("Evil", x: 100, karma: 50);
        var harmful = TargetWorld.Skill(1, "ONE", ("effectPoint", "-10"));
        var helpful = TargetWorld.Skill(2, "ONE", ("effectPoint", "10"));

        TargetRules.CheckPvpSkill(caster, peaceful, harmful).Should().BeFalse("a player with no karma is peaceful");
        TargetRules.CheckPvpSkill(caster, evil, harmful).Should().BeTrue();
        TargetRules.CheckPvpSkill(caster, peaceful, helpful).Should().BeTrue("a skill that is not harmful reaches anyone");
    }

    [Fact]
    public void A_harmful_skill_does_not_reach_a_party_mate_or_a_clan_mate()
    {
        var caster = _world.Player("Caster", clanId: 7);
        var partner = _world.Player("Partner", x: 100, clanId: 7, karma: 50);
        var clanless = _world.Player("Clanless", x: 100, karma: 50);
        _world.Party(caster, partner);
        var harmful = TargetWorld.Skill(1, "ONE", ("effectPoint", "-10"));

        TargetRules.CheckPvpSkill(caster, partner, harmful).Should().BeFalse("a party mate, and a clan mate, is never reached");
        TargetRules.CheckPvpSkill(caster, clanless, harmful).Should().BeTrue("the clanless player has karma");
    }

    [Fact]
    public void An_area_skill_does_not_hit_the_caster_the_dead_the_party_or_a_monster_hitting_a_monster()
    {
        var caster = _world.Player("Caster");
        var mate = _world.Player("Mate", x: 100);
        var fallen = _world.Player("Fallen", x: 100);
        fallen.Die();
        _world.Party(caster, mate);
        var stranger = _world.Player("Stranger", x: 100);
        var skill = TargetWorld.Skill(1, "AREA", ("effectPoint", "-10"));

        TargetRules.CheckForAreaOffensiveSkills(caster, caster, skill, sourceInArena: false).Should().BeFalse("the caster");
        TargetRules.CheckForAreaOffensiveSkills(caster, fallen, skill, sourceInArena: false).Should().BeFalse("the dead");
        TargetRules.CheckForAreaOffensiveSkills(caster, mate, skill, sourceInArena: false).Should().BeFalse("the party");
        TargetRules.CheckForAreaOffensiveSkills(caster, stranger, skill, sourceInArena: false).Should().BeFalse("a peaceful stranger");
        TargetRules.CheckForAreaOffensiveSkills(caster, _world.Monster(0, 0), skill, sourceInArena: false).Should().BeTrue("a player may hit a monster");

        var monster = _world.Monster(0, 0);
        var otherMonster = _world.Monster(100, 0);
        TargetRules.CheckForAreaOffensiveSkills(monster, otherMonster, skill, sourceInArena: false).Should().BeFalse("a monster does not hit a monster");
    }
}
