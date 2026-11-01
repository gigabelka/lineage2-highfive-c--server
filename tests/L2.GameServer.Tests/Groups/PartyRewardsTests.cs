using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Groups;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Groups;

/// <summary>
/// The rewards of a party against the arithmetic of the reference's <c>Party</c>: the bonus by size, the cutoffs, the split by squared levels and
/// the split of the adena. The reference has no worked numbers for them, so each expected value is the reference's expression for the inputs.
/// </summary>
public sealed class PartyRewardsTests
{
    private readonly WorldFixture _world = WorldFixture.Create();

    private Player NewPlayer(string name, int level, int x = 0)
    {
        var player = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), name, level);
        player.SpawnMe(x, 0, 0);
        return player;
    }

    private static PartySettings Settings(Func<PartySettings, PartySettings>? change = null)
    {
        var settings = TestParties.Default;
        return change is null ? settings : change(settings);
    }

    [Fact]
    public void The_bonus_rises_with_the_size_of_the_party_and_the_party_rate_applies_from_two_members()
    {
        var settings = Settings();

        PartyRewards.ExpBonus(1, settings).Should().Be(1);
        PartyRewards.ExpBonus(2, settings).Should().BeApproximately(1.10, 1e-12);
        PartyRewards.ExpBonus(5, settings).Should().BeApproximately(1.40, 1e-12);
        PartyRewards.ExpBonus(9, settings).Should().BeApproximately(2.20, 1e-12);
        PartyRewards.ExpBonus(12, settings).Should().Be(PartyRewards.ExpBonus(9, settings), "the table ends at nine members");
        PartyRewards.ExpBonus(2, settings with { RatePartyXp = 0 }).Should().Be(0, "the party rate multiplies the bonus from two members on");
        PartyRewards.ExpBonus(1, settings with { RatePartyXp = 0 }).Should().Be(1, "a single member has no party bonus to rate");
        PartyRewards.SpBonus(2, settings with { RatePartySp = 2 }).Should().BeApproximately(2.20, 1e-12);
    }

    [Fact]
    public void Two_equal_members_share_the_experience_and_the_sp_with_the_bonus_by_their_squared_levels()
    {
        var first = NewPlayer("First", level: 20);
        var second = NewPlayer("Second", level: 20);

        var shares = PartyRewards.SplitExpAndSp(1000, 100, [first, second], topLevel: 20, instanceId: 0, Settings());

        shares.Select(share => share.Member).Should().Equal(first, second);
        shares[0].Exp.Should().Be(550, "1000 times the bonus 1.10, halved");
        shares[1].Exp.Should().Be(550);
        shares[0].Sp.Should().BeApproximately(55, 1e-9, "100 times the bonus 1.10, halved");
    }

    [Fact]
    public void A_member_with_a_servitor_takes_the_servitor_s_multiplier_of_its_share()
    {
        var first = NewPlayer("First", level: 20);
        var second = NewPlayer("Second", level: 20);
        var servitor = new Servitor(first.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(14114, level: 37, type: "Pet"), first, 1111, 1_200_000);
        servitor.SetExpMultiplier(0.5f);
        first.Summon = servitor;

        var shares = PartyRewards.SplitExpAndSp(1000, 100, [first, second], topLevel: 20, instanceId: 0, Settings());

        shares.Single(share => share.Member == first).Exp.Should().Be(275, "the reference's share of 550 is halved by the servitor's multiplier");
        shares.Single(share => share.Member == second).Exp.Should().Be(550, "a member with no servitor has the multiplier one");
    }

    [Fact]
    public void A_dead_member_gets_nothing_but_still_counts_in_the_sum_of_the_squared_levels()
    {
        var first = NewPlayer("First", level: 20);
        var second = NewPlayer("Second", level: 20);
        var dead = NewPlayer("Dead", level: 20);
        dead.Die();

        var shares = PartyRewards.SplitExpAndSp(1000, 100, [first, second, dead], topLevel: 20, instanceId: 0, Settings());

        shares.Select(share => share.Member).Should().Equal(first, second);
        shares.Should().OnlyContain(share => share.Exp == 400, "1000 times the bonus of three members, 1.20, over three equal shares");
    }

    [Fact]
    public void The_level_cutoff_leaves_out_a_member_more_than_the_cutoff_level_below_the_top()
    {
        var top = NewPlayer("Top", level: 80);
        var low = NewPlayer("Low", level: 50);

        var shares = PartyRewards.SplitExpAndSp(1000, 100, [top, low], topLevel: 80, instanceId: 0, Settings());

        shares.Select(share => share.Member).Should().Equal(new[] { top }, "the level cutoff is 20, and the gap is 30");
        shares[0].Exp.Should().Be(1000, "the only valid member takes the whole reward, with a bonus of one");
    }

    [Fact]
    public void The_percentage_cutoff_keeps_only_the_members_whose_squared_level_reaches_the_threshold()
    {
        var top = NewPlayer("Top", level: 40);
        var low = NewPlayer("Low", level: 20);
        var settings = Settings(s => s with { XpCutoffMethod = PartyExpType.Percentage, XpCutoffPercent = 50 });

        var shares = PartyRewards.SplitExpAndSp(1000, 100, [top, low], topLevel: 40, instanceId: 0, settings);

        shares.Select(share => share.Member).Should().Equal(new[] { top }, "400 times 100 is below 1,600 times 50 for the low member, but not for the top one");
    }

    [Fact]
    public void The_auto_cutoff_keeps_a_member_whose_squared_level_is_at_least_the_mean_over_the_square_of_the_count()
    {
        var top = NewPlayer("Top", level: 40);
        var low = NewPlayer("Low", level: 20);
        var settings = Settings(s => s with { XpCutoffMethod = PartyExpType.Auto });

        var shares = PartyRewards.SplitExpAndSp(1000, 100, [top, low], topLevel: 40, instanceId: 0, settings);

        shares.Select(share => share.Member).Should().Equal(new[] { top }, "the threshold is 2,000 over 4, which is 500, and 400 is below it");
    }

    [Fact]
    public void The_high_five_cutoff_gives_a_member_the_share_of_its_level_gap_and_nothing_in_a_gap_with_no_share()
    {
        var top = NewPlayer("Top", level: 30);
        var middle = NewPlayer("Middle", level: 16);
        var none = Settings(s => s with { XpCutoffMethod = PartyExpType.None });
        var highFive = Settings(s => s with { XpCutoffMethod = PartyExpType.HighFive });

        var untouched = PartyRewards.SplitExpAndSp(1000, 100, [top, middle], topLevel: 30, instanceId: 0, none);
        var cut = PartyRewards.SplitExpAndSp(1000, 100, [top, middle], topLevel: 30, instanceId: 0, highFive);

        // The gap 14 is the second one of the default list, which gives 30 per cent.
        cut[0].Exp.Should().Be(untouched[0].Exp, "the top member is in the first gap, which gives all of its share");
        cut[1].Exp.Should().BeApproximately(untouched[1].Exp * 0.30, 1e-9);
        cut[1].Sp.Should().BeApproximately(untouched[1].Sp * 0.30, 1e-9);

        var narrow = highFive with { XpCutoffGaps = [new LevelGap(0, 9)], XpCutoffGapPercents = [100] };
        var nowhere = PartyRewards.SplitExpAndSp(1000, 100, [top, middle], topLevel: 30, instanceId: 0, narrow);
        nowhere.Should().Contain(share => share.Member == middle && share.Exp == 0 && share.Sp == 0, "a gap of 14 is in no listed gap");
    }

    [Fact]
    public void A_zero_party_experience_rate_gives_a_party_no_experience_but_keeps_the_sp()
    {
        var first = NewPlayer("First", level: 20);
        var second = NewPlayer("Second", level: 20);
        var shipped = Settings(s => s with { RatePartyXp = 0 });

        var shares = PartyRewards.SplitExpAndSp(1000, 100, [first, second], topLevel: 20, instanceId: 0, shipped);

        shares.Should().OnlyContain(share => share.Exp == 0);
        shares.Should().OnlyContain(share => Math.Abs(share.Sp - 55) < 1e-9);
    }

    [Fact]
    public void The_adena_remainder_goes_one_each_from_the_start_index_round_the_list()
    {
        var first = NewPlayer("First", level: 20);
        var second = NewPlayer("Second", level: 20);
        var third = NewPlayer("Third", level: 20);

        var shares = PartyRewards.SplitAdena([first, second, third], adena: 10, startIndex: 1);

        shares.Select(share => share.Adena).Should().Equal(3, 4, 3);
        shares.Select(share => share.Member).Should().Equal(first, second, third);
    }

    [Fact]
    public void A_member_with_no_adena_to_take_is_left_out_of_the_adena_split()
    {
        var first = NewPlayer("First", level: 20);
        var second = NewPlayer("Second", level: 20);
        var third = NewPlayer("Third", level: 20);

        var shares = PartyRewards.SplitAdena([first, second, third], adena: 2, startIndex: 2);

        shares.Select(share => share.Member).Should().Equal(first, third);
        shares.Sum(share => share.Adena).Should().Be(2);
    }

    [Fact]
    public void No_adena_is_split_among_no_members_or_when_there_is_none()
    {
        var first = NewPlayer("First", level: 20);

        PartyRewards.SplitAdena([], adena: 10, startIndex: 0).Should().BeEmpty();
        PartyRewards.SplitAdena([first], adena: 0, startIndex: 0).Should().BeEmpty();
    }
}
