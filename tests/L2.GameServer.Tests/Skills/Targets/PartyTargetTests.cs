using FluentAssertions;
using L2.GameServer.Skills.Targets;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills.Targets;

public sealed class PartyTargetTests
{
    private readonly TargetWorld _world = new();

    [Fact]
    public void Party_reaches_the_caster_and_its_party_members_in_range_with_their_summons()
    {
        var caster = _world.Player("Caster");
        var near = _world.Player("Near", x: 100);
        var far = _world.Player("Far", x: 900);
        var nearSummon = _world.ServitorOf(near, x: 100);
        _world.Party(caster, near, far);
        var skill = TargetWorld.Skill(1, "PARTY", ("affectRange", "500"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(caster, near, nearSummon);
        skill.GetTargetList(caster, onlyFirst: true, target: null).ShouldReachExactly(caster);
    }

    [Fact]
    public void A_summon_that_casts_a_party_skill_reaches_its_owner_in_range()
    {
        var owner = _world.Player("Owner");
        var servitor = _world.ServitorOf(owner);
        var skill = TargetWorld.Skill(1, "PARTY", ("affectRange", "500"));

        skill.GetTargetList(servitor, onlyFirst: false, target: null).ShouldReachExactly(servitor, owner);
    }

    [Fact]
    public void Party_member_reaches_a_living_member_its_own_summon_and_its_owner()
    {
        var caster = _world.Player("Caster");
        var mate = _world.Player("Mate", x: 100);
        var stranger = _world.Player("Stranger", x: 100);
        _world.Party(caster, mate);
        var ownServitor = _world.ServitorOf(caster, x: 100);
        var skill = TargetWorld.Skill(1, "PARTY_MEMBER");

        skill.GetTargetList(caster, onlyFirst: false, target: mate).ShouldReachExactly(mate);
        skill.GetTargetList(caster, onlyFirst: false, target: stranger).Should().BeEmpty("a player outside the party");
        skill.GetTargetList(caster, onlyFirst: false, target: ownServitor).ShouldReachExactly(ownServitor);
        skill.GetTargetList(ownServitor, onlyFirst: false, target: caster).ShouldReachExactly(caster);
        mate.Die();
        skill.GetTargetList(caster, onlyFirst: false, target: mate).Should().BeEmpty("a dead member is not reached");
    }

    [Fact]
    public void Party_not_me_reaches_the_living_members_within_the_party_range_and_the_affect_range_with_their_summons()
    {
        var caster = _world.Player("Caster");
        var near = _world.Player("Near", x: 400);
        var nearSummon = _world.ServitorOf(near, x: 400);
        var beyondPartyRange = _world.Player("Beyond", x: 2000);
        var fallen = _world.Player("Fallen", x: 100);
        fallen.Die();
        _world.Party(caster, near, beyondPartyRange, fallen);

        TargetWorld.Skill(1, "PARTY_NOTME").GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(near, nearSummon);
        TargetWorld.Skill(2, "PARTY_NOTME", ("affectRange", "300")).GetTargetList(caster, onlyFirst: false, target: null).Should().BeEmpty(
            "the member is 400 away, and the affect range is 300");
    }

    [Fact]
    public void Party_other_reaches_a_living_party_member_and_the_force_buffs_reach_one_kind_of_class_only()
    {
        var caster = _world.Player("Caster");
        var fighter = _world.Player("Fighter", x: 100);
        var mage = _world.Player("Mage", x: 100, classId: 10);
        _world.Party(caster, fighter, mage);
        var plain = TargetWorld.Skill(1, "PARTY_OTHER");
        var fightersForceBuff = TargetWorld.Skill(426, "PARTY_OTHER");
        var magesForceBuff = TargetWorld.Skill(427, "PARTY_OTHER");

        plain.GetTargetList(caster, onlyFirst: false, target: fighter).ShouldReachExactly(fighter);
        plain.GetTargetList(caster, onlyFirst: false, target: caster).Should().BeEmpty("the caster is not the other");
        fightersForceBuff.GetTargetList(caster, onlyFirst: false, target: mage).Should().BeEmpty("a mage is not reached by the fighters' force buff");
        fightersForceBuff.GetTargetList(caster, onlyFirst: false, target: fighter).ShouldReachExactly(fighter);
        magesForceBuff.GetTargetList(caster, onlyFirst: false, target: fighter).Should().BeEmpty("a fighter is not reached by the mages' force buff");
        magesForceBuff.GetTargetList(caster, onlyFirst: false, target: mage).ShouldReachExactly(mage);
    }

    [Fact]
    public void Target_party_reaches_the_party_of_the_target_in_range_of_the_target()
    {
        var leader = _world.Player("Leader", x: 1000);
        var mate = _world.Player("Mate", x: 1100);
        var distant = _world.Player("Distant", x: 5000);
        _world.Party(leader, mate, distant);
        var caster = _world.Player("Caster");
        var skill = TargetWorld.Skill(1, "TARGET_PARTY", ("affectRange", "500"));

        skill.GetTargetList(caster, onlyFirst: false, target: mate).ShouldReachExactly(leader, mate);

        var alone = _world.Player("Alone");
        skill.GetTargetList(caster, onlyFirst: false, target: alone).ShouldReachExactly(alone);
    }

    [Fact]
    public void Party_clan_reaches_the_clan_mates_and_the_party_mates_in_range_with_their_summons()
    {
        var caster = _world.Player("Caster", clanId: 7);
        var clanMate = _world.Player("ClanMate", x: 100, clanId: 7);
        _world.Player("Outsider", x: 100, clanId: 8);
        var skill = TargetWorld.Skill(1, "PARTY_CLAN", ("affectRange", "500"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(caster, clanMate);
        skill.GetTargetList(caster, onlyFirst: true, target: null).ShouldReachExactly(caster);
    }

    [Fact]
    public void Command_channel_reaches_the_party_of_the_caster_in_range_and_the_caster_alone_with_no_party()
    {
        var caster = _world.Player("Caster");
        var near = _world.Player("Near", x: 100);
        var far = _world.Player("Far", x: 900);
        var skill = TargetWorld.Skill(1, "COMMAND_CHANNEL", ("affectRange", "500"));

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(caster);
        _world.Party(caster, near, far);

        skill.GetTargetList(caster, onlyFirst: false, target: null).ShouldReachExactly(caster, near);
    }
}
