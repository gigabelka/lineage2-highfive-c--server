using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Groups;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Groups;

public sealed class PartyTests
{
    private readonly WorldFixture _world = WorldFixture.Create();

    private Player NewPlayer(string name, int level = 20, int x = 0)
    {
        var player = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), name, level);
        player.SpawnMe(x, 0, 0);
        return player;
    }

    private Party NewParty(Player leader, PartyDistributionType distribution = PartyDistributionType.FindersKeepers, PartySettings? settings = null) =>
        new(leader, distribution, settings ?? TestParties.Default, _world.Scheduler);

    private static List<PartyNotice> Record(Party party)
    {
        var notices = new List<PartyNotice>();
        party.Notified += notices.Add;
        return notices;
    }

    private static Func<Player, int, bool> AnyRoom => (_, _) => true;

    [Fact]
    public void The_leader_is_the_first_member_and_the_party_is_the_leaders_party()
    {
        var leader = NewPlayer("Leader", level: 20);

        var party = NewParty(leader);

        party.Leader.Should().BeSameAs(leader);
        party.Members.Should().Equal(leader);
        leader.Party.Should().BeSameAs(party);
        party.IsLeader(leader).Should().BeTrue();
        party.Level.Should().Be(20);
    }

    [Fact]
    public void A_joining_member_is_appended_and_raises_the_party_level()
    {
        var leader = NewPlayer("Leader", level: 20);
        var party = NewParty(leader);
        var notices = Record(party);
        var joiner = NewPlayer("Joiner", level: 25);

        party.AddMember(joiner).Should().BeTrue();

        party.Members.Should().Equal(leader, joiner);
        party.Level.Should().Be(25);
        joiner.Party.Should().BeSameAs(party);
        notices.Should().ContainSingle(notice => notice.Kind == PartyNoticeKind.MemberJoined && notice.Subject == joiner);
    }

    [Fact]
    public void A_player_who_is_a_member_already_or_is_in_another_party_is_refused()
    {
        var leader = NewPlayer("Leader");
        var party = NewParty(leader);
        var outsider = NewPlayer("Outsider");
        NewParty(outsider);

        party.AddMember(leader).Should().BeFalse("a member joins once");
        party.AddMember(outsider).Should().BeFalse("the player is in another party");
        party.MemberCount.Should().Be(1);
    }

    [Fact]
    public void A_leader_who_is_in_a_party_already_cannot_make_another()
    {
        var leader = NewPlayer("Leader");
        NewParty(leader);

        var act = () => NewParty(leader);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void A_tenth_member_is_refused()
    {
        var party = NewParty(NewPlayer("Leader"));
        for (var i = 2; i <= Party.MaxMembers; i++)
        {
            party.AddMember(NewPlayer($"Member{i}")).Should().BeTrue();
        }

        party.AddMember(NewPlayer("Tenth")).Should().BeFalse();
        party.MemberCount.Should().Be(Party.MaxMembers);
    }

    [Fact]
    public void A_member_who_leaves_a_party_of_three_is_removed_and_the_other_two_stay()
    {
        var leader = NewPlayer("Leader");
        var middle = NewPlayer("Middle");
        var last = NewPlayer("Last");
        var party = NewParty(leader);
        party.AddMember(middle);
        party.AddMember(last);
        var notices = Record(party);

        party.RemoveMember(middle, PartyLeaveReason.Left);

        party.Members.Should().Equal(leader, last);
        middle.IsInParty.Should().BeFalse();
        notices.Should().ContainSingle(notice => notice.Kind == PartyNoticeKind.MemberLeft && notice.Subject == middle);
    }

    [Fact]
    public void Leaving_a_party_of_two_disperses_it_for_both_members()
    {
        var leader = NewPlayer("Leader");
        var member = NewPlayer("Member");
        var party = NewParty(leader);
        party.AddMember(member);
        var notices = Record(party);

        party.RemoveMember(member, PartyLeaveReason.Left);

        party.MemberCount.Should().Be(0);
        leader.IsInParty.Should().BeFalse();
        member.IsInParty.Should().BeFalse();
        notices.Select(notice => notice.Kind).Should().Contain(PartyNoticeKind.Disbanded);
    }

    [Fact]
    public void A_leader_who_leaves_a_larger_party_disperses_it_while_the_alt_rule_is_off()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third");
        var party = NewParty(leader);
        party.AddMember(second);
        party.AddMember(third);

        party.RemoveMember(leader, PartyLeaveReason.Left);

        party.MemberCount.Should().Be(0);
        second.IsInParty.Should().BeFalse();
        third.IsInParty.Should().BeFalse();
    }

    [Fact]
    public void With_the_alt_rule_a_leader_who_leaves_hands_the_party_to_the_next_member()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third");
        var party = NewParty(leader, settings: TestParties.Default with { AltLeavePartyLeader = true });
        party.AddMember(second);
        party.AddMember(third);
        var notices = Record(party);

        party.RemoveMember(leader, PartyLeaveReason.Left);

        party.Members.Should().Equal(second, third);
        party.Leader.Should().BeSameAs(second);
        leader.IsInParty.Should().BeFalse();
        notices.Should().Contain(notice => notice.Kind == PartyNoticeKind.LeaderChanged && notice.Subject == second);
    }

    [Fact]
    public void A_disconnected_leader_is_replaced_even_while_the_alt_rule_is_off()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third");
        var party = NewParty(leader);
        party.AddMember(second);
        party.AddMember(third);
        var notices = Record(party);

        party.RemoveMember(leader, PartyLeaveReason.Disconnected);

        party.Members.Should().Equal(second, third);
        party.Leader.Should().BeSameAs(second);
        var kinds = notices.Select(notice => notice.Kind);
        kinds.Should().Contain(PartyNoticeKind.MemberDisconnected).And.Contain(PartyNoticeKind.LeaderChanged);
    }

    [Fact]
    public void The_party_level_is_the_highest_member_level_and_falls_when_the_highest_member_leaves()
    {
        var leader = NewPlayer("Leader", level: 20);
        var second = NewPlayer("Second", level: 30);
        var third = NewPlayer("Third", level: 25);
        var party = NewParty(leader);
        party.AddMember(second);
        party.AddMember(third);
        party.Level.Should().Be(30);

        party.RemoveMember(second, PartyLeaveReason.Left);

        party.Level.Should().Be(25);
    }

    [Fact]
    public void An_expelled_member_is_reported_as_expelled()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third");
        var party = NewParty(leader);
        party.AddMember(second);
        party.AddMember(third);
        var notices = Record(party);

        party.RemoveMember(second, PartyLeaveReason.Expelled);

        notices.Should().ContainSingle(notice => notice.Kind == PartyNoticeKind.MemberExpelled && notice.Subject == second);
    }

    [Fact]
    public void Choosing_a_new_leader_swaps_places_with_the_old_leader()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third");
        var party = NewParty(leader);
        party.AddMember(second);
        party.AddMember(third);
        var notices = Record(party);

        party.SetLeader(third).Should().BeTrue();

        party.Members.Should().Equal(third, second, leader);
        notices.Should().ContainSingle(notice => notice.Kind == PartyNoticeKind.LeaderChanged && notice.Subject == third);
    }

    [Fact]
    public void A_player_who_is_not_a_member_or_is_the_leader_already_is_not_chosen_as_leader()
    {
        var leader = NewPlayer("Leader");
        var member = NewPlayer("Member");
        var outsider = NewPlayer("Outsider");
        var party = NewParty(leader);
        party.AddMember(member);

        party.SetLeader(outsider).Should().BeFalse();
        party.SetLeader(leader).Should().BeFalse();

        party.Members.Should().Equal(leader, member);
    }

    [Fact]
    public void A_member_is_found_by_its_name_whatever_the_case()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var party = NewParty(leader);
        party.AddMember(second);

        party.FindMember("SECOND").Should().BeSameAs(second);
        party.FindMember("Nobody").Should().BeNull();
    }

    [Fact]
    public void Disbanding_tells_the_members_first_and_chooses_no_new_leader_even_with_the_alt_rule()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third");
        var party = NewParty(leader, settings: TestParties.Default with { AltLeavePartyLeader = true });
        party.AddMember(second);
        party.AddMember(third);
        var notices = Record(party);

        party.Disband();

        notices.Select(notice => notice.Kind).Should().Equal(PartyNoticeKind.Disbanded);
        party.MemberCount.Should().Be(0);
        new[] { leader, second, third }.Should().OnlyContain(player => !player.IsInParty);
        party.AddMember(NewPlayer("Late")).Should().BeFalse("a dispersed party takes no member");
    }

    [Fact]
    public void Finders_keepers_gives_the_loot_to_the_reference_player()
    {
        var leader = NewPlayer("Leader");
        var member = NewPlayer("Member");
        var party = NewParty(leader);
        party.AddMember(member);

        party.ChooseLooter(member, itemId: 57, spoil: false, target: leader, AnyRoom).Should().BeSameAs(member);
    }

    [Fact]
    public void By_turn_takes_the_members_in_turn_from_the_one_after_the_leader_and_skips_one_out_of_range()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third", x: 5000);
        var party = NewParty(leader, PartyDistributionType.ByTurn);
        party.AddMember(second);
        party.AddMember(third);

        party.ChooseLooter(leader, 57, spoil: false, target: leader, AnyRoom).Should().BeSameAs(second);
        party.ChooseLooter(leader, 57, spoil: false, target: leader, AnyRoom).Should().BeSameAs(leader, "the third member is out of range");
        party.ChooseLooter(leader, 57, spoil: false, target: leader, AnyRoom).Should().BeSameAs(second);
    }

    [Fact]
    public void A_spoil_stays_with_the_sweeper_under_the_rules_that_leave_it_there_and_the_turn_does_not_move()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var party = NewParty(leader, PartyDistributionType.ByTurn);
        party.AddMember(second);

        party.ChooseLooter(second, 57, spoil: true, target: leader, AnyRoom).Should().BeSameAs(second);
        party.ChooseLooter(second, 57, spoil: false, target: leader, AnyRoom).Should().BeSameAs(second, "the turn was still the first member's");
    }

    [Fact]
    public void A_member_with_no_room_for_the_item_is_not_chosen_by_the_random_rule()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third");
        var party = NewParty(leader, PartyDistributionType.RandomIncludingSpoil);
        party.AddMember(second);
        party.AddMember(third);

        for (var i = 0; i < 20; i++)
        {
            party.ChooseLooter(leader, 57, spoil: true, target: leader, (member, _) => member == third).Should().BeSameAs(third);
        }
    }

    [Fact]
    public void When_no_member_can_take_the_item_the_reference_player_keeps_it()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var party = NewParty(leader, PartyDistributionType.ByTurnIncludingSpoil);
        party.AddMember(second);

        party.ChooseLooter(leader, 57, spoil: false, target: leader, (_, _) => false).Should().BeSameAs(leader);
    }

    [Fact]
    public void Adena_goes_to_the_members_in_range_and_the_whole_sum_is_paid()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third", x: 5000);
        var party = NewParty(leader);
        party.AddMember(second);
        party.AddMember(third);

        var shares = party.DistributeAdena(5, leader);

        shares.Select(share => share.Member).Should().Equal(leader, second);
        shares.Sum(share => share.Adena).Should().Be(5);
    }

    [Fact]
    public void No_adena_is_split_when_there_is_none()
    {
        var leader = NewPlayer("Leader");
        var party = NewParty(leader);

        party.DistributeAdena(0, leader).Should().BeEmpty();
    }

    [Fact]
    public void A_loot_change_passes_when_every_member_but_the_leader_approves()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var third = NewPlayer("Third");
        var party = NewParty(leader);
        party.AddMember(second);
        party.AddMember(third);
        var notices = Record(party);

        party.RequestLootChange(PartyDistributionType.ByTurn).Should().BeTrue();
        notices.Should().ContainSingle(notice => notice.Kind == PartyNoticeKind.LootChangeRequested && notice.Subject == leader && notice.Distribution == PartyDistributionType.ByTurn);

        party.AnswerLootChange(second, approve: true);
        party.DistributionType.Should().Be(PartyDistributionType.FindersKeepers, "one answer of two is not enough");

        party.AnswerLootChange(third, approve: true);
        party.DistributionType.Should().Be(PartyDistributionType.ByTurn);
        party.IsLootChangePending.Should().BeFalse();
        notices.Should().Contain(notice => notice.Kind == PartyNoticeKind.LootChanged && notice.Distribution == PartyDistributionType.ByTurn);
    }

    [Fact]
    public void A_refusal_cancels_a_loot_change()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var party = NewParty(leader);
        party.AddMember(second);
        var notices = Record(party);
        party.RequestLootChange(PartyDistributionType.RandomIncludingSpoil);

        party.AnswerLootChange(second, approve: false);

        party.DistributionType.Should().Be(PartyDistributionType.FindersKeepers);
        party.IsLootChangePending.Should().BeFalse();
        notices.Select(notice => notice.Kind).Should().Contain(PartyNoticeKind.LootChangeCancelled);
    }

    [Fact]
    public void A_loot_change_without_the_answers_in_time_is_cancelled()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var party = NewParty(leader);
        party.AddMember(second);
        party.RequestLootChange(PartyDistributionType.ByTurn);

        _world.Scheduler.Advance(Party.LootChangeTimeout);

        party.DistributionType.Should().Be(PartyDistributionType.FindersKeepers);
        party.IsLootChangePending.Should().BeFalse();
    }

    [Fact]
    public void An_answer_from_outside_the_party_does_not_count_and_a_second_request_is_refused()
    {
        var leader = NewPlayer("Leader");
        var second = NewPlayer("Second");
        var outsider = NewPlayer("Outsider");
        var party = NewParty(leader);
        party.AddMember(second);
        party.RequestLootChange(PartyDistributionType.ByTurn).Should().BeTrue();

        party.RequestLootChange(PartyDistributionType.ByTurnIncludingSpoil).Should().BeFalse("one request is pending");
        party.AnswerLootChange(outsider, approve: true);
        party.AnswerLootChange(outsider, approve: true);

        party.IsLootChangePending.Should().BeTrue();
        party.DistributionType.Should().Be(PartyDistributionType.FindersKeepers);
    }
}
