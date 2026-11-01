#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/groups/Party.java (getValidMembers, getBaseExpSpBonus, getExpBonus, getSpBonus, distributeXpAndSp, calculateExpSpPartyCutoff and distributeAdena) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Stats;

namespace L2.GameServer.Groups;

/// <summary>The experience and the SP that one member of a party gets from a kill.</summary>
public readonly record struct PartyExpShare(Player Member, double Exp, double Sp);

/// <summary>The adena that one member of a party gets from a kill.</summary>
public readonly record struct PartyAdenaShare(Player Member, long Adena);

/// <summary>
/// The rewards of a party as pure functions of the members and the settings: the bonus of the party's size, the cutoff of the members who are far
/// below the top level, the split of the experience and the SP by the squared levels, and the split of the adena. The randomness of the adena's
/// remainder is passed in, so a test can fix it.
/// </summary>
public static class PartyRewards
{
    /// <summary>The bonus by the size of the party, from one member to nine. From two members on it is multiplied by the party rate.</summary>
    private static readonly double[] BonusExpSp = [1.0, 1.10, 1.20, 1.30, 1.40, 1.50, 2.0, 2.10, 2.20];

    /// <summary>The experience bonus of a party of <paramref name="memberCount"/> members, with the party rate for two or more.</summary>
    public static double ExpBonus(int memberCount, PartySettings settings) => Bonus(memberCount, settings.RatePartyXp);

    /// <summary>The SP bonus of a party of <paramref name="memberCount"/> members, with the party rate for two or more.</summary>
    public static double SpBonus(int memberCount, PartySettings settings) => Bonus(memberCount, settings.RatePartySp);

    private static double Bonus(int memberCount, double rate)
    {
        var bonus = BonusExpSp[Math.Clamp(memberCount - 1, 0, BonusExpSp.Length - 1)];
        return memberCount < 2 ? bonus : bonus * rate;
    }

    /// <summary>
    /// The members who share the experience of a kill, by the cutoff method. The methods that look at the instance take only the members in the
    /// instance of the kill. <see cref="PartyExpType.Auto"/> takes all of them when only one took part.
    /// </summary>
    /// <param name="rewarded">The members who took part in the kill, dead or alive.</param>
    /// <param name="topLevel">The highest level among them.</param>
    /// <param name="instanceId">The instance of the kill.</param>
    /// <param name="settings">The cutoff method and its values.</param>
    public static IReadOnlyList<Player> ValidMembers(IReadOnlyList<Player> rewarded, int topLevel, int instanceId, PartySettings settings)
    {
        switch (settings.XpCutoffMethod)
        {
            case PartyExpType.Level:
                return rewarded.Where(member => member.InstanceId == instanceId && topLevel - member.Level <= settings.XpCutoffLevel).ToList();

            case PartyExpType.Percentage:
            {
                var sqLevelSum = rewarded.Where(member => member.InstanceId == instanceId).Sum(member => member.Level * member.Level);
                return rewarded
                    .Where(member => member.InstanceId == instanceId && member.Level * member.Level * 100 >= sqLevelSum * settings.XpCutoffPercent)
                    .ToList();
            }

            case PartyExpType.Auto:
            {
                if (rewarded.Count - 1 < 1)
                {
                    return rewarded;
                }

                // The reference divides the integer sum by the square of the count, rounding down.
                var sqLevelSum = rewarded.Sum(member => member.Level * member.Level);
                var threshold = sqLevelSum / (rewarded.Count * rewarded.Count);
                return rewarded
                    .Where(member => member.InstanceId == instanceId && member.Level * member.Level >= threshold)
                    .ToList();
            }

            default:
                // None and HighFive: every member in the instance of the kill shares, and HighFive cuts later by the level gap.
                return rewarded.Where(member => member.InstanceId == instanceId).ToList();
        }
    }

    /// <summary>
    /// The experience and SP of one kill, shared by the members who are valid under the cutoff. Each share is the reward times the party bonus
    /// times the member's squared level over the sum of the squared levels of the valid members. A dead member gets nothing, but it still counts
    /// in the sum, as the reference counts it.
    /// </summary>
    /// <param name="xpReward">The experience of the kill, before the party bonus.</param>
    /// <param name="spReward">The SP of the kill, before the party bonus.</param>
    /// <param name="rewarded">The members who took part in the kill.</param>
    /// <param name="topLevel">The highest level among them.</param>
    /// <param name="instanceId">The instance of the kill.</param>
    /// <param name="settings">The party settings.</param>
    public static IReadOnlyList<PartyExpShare> SplitExpAndSp(
        double xpReward,
        double spReward,
        IReadOnlyList<Player> rewarded,
        int topLevel,
        int instanceId,
        PartySettings settings)
    {
        var valid = ValidMembers(rewarded, topLevel, instanceId, settings);
        if (valid.Count == 0)
        {
            return [];
        }

        var xp = xpReward * ExpBonus(valid.Count, settings);
        var sp = spReward * SpBonus(valid.Count, settings);
        var sqLevelSum = valid.Sum(member => member.Level * member.Level);
        var shares = new List<PartyExpShare>();
        foreach (var member in rewarded)
        {
            if (member.IsDead || !valid.Contains(member))
            {
                continue;
            }

            // The servitor's multiplier scales the member's share, as the reference's penalty does; a member with no servitor has the multiplier 1.
            var penalty = member.Summon is Servitor servitor ? servitor.ExpMultiplier : 1;
            var preCalculation = (double)(member.Level * member.Level) / sqLevelSum * penalty;
            var addExp = Geometry.JavaRound(member.CalcStat(Stat.ExpSpRate, xp * preCalculation, null, null));
            var addSp = member.CalcStat(Stat.ExpSpRate, sp * preCalculation, null, null);
            shares.Add(Cutoff(member, topLevel, addExp, addSp, settings));
        }

        return shares;
    }

    /// <summary>
    /// The share of one member after its class multipliers, and after the level-gap cutoff of <see cref="PartyExpType.HighFive"/>. A member whose
    /// gap is in no listed gap gets nothing; the reference sends it nothing either, though it still counts the member in the bonus.
    /// </summary>
    private static PartyExpShare Cutoff(Player member, int topLevel, double addExp, double addSp, PartySettings settings)
    {
        var balance = member.Combat.ClassBalance;
        var exp = addExp * balance.Multiplier(ClassBalanceKey.ExpAmountMultipliers, member.ClassId);
        var sp = addSp * balance.Multiplier(ClassBalanceKey.SpAmountMultipliers, member.ClassId);
        if (settings.XpCutoffMethod != PartyExpType.HighFive)
        {
            return new PartyExpShare(member, exp, sp);
        }

        var levelDiff = topLevel - member.Level;
        for (var i = 0; i < settings.XpCutoffGaps.Count; i++)
        {
            var gap = settings.XpCutoffGaps[i];
            if (levelDiff >= gap.From && levelDiff <= gap.To)
            {
                var percent = settings.XpCutoffGapPercents[i];
                return new PartyExpShare(member, exp * percent / 100, sp * percent / 100);
            }
        }

        return new PartyExpShare(member, 0, 0);
    }

    /// <summary>
    /// The adena split evenly among the eligible members. The remainder goes one each to the members, round the list, from
    /// <paramref name="startIndex"/>. A member whose share is zero is left out.
    /// </summary>
    public static IReadOnlyList<PartyAdenaShare> SplitAdena(IReadOnlyList<Player> eligible, long adena, int startIndex)
    {
        if (eligible.Count == 0 || adena <= 0)
        {
            return [];
        }

        var amounts = new long[eligible.Count];
        Array.Fill(amounts, adena / eligible.Count);
        var remainder = adena % eligible.Count;
        for (var i = 0; i < remainder; i++)
        {
            amounts[(startIndex + i) % eligible.Count]++;
        }

        var shares = new List<PartyAdenaShare>();
        for (var i = 0; i < amounts.Length; i++)
        {
            if (amounts[i] > 0)
            {
                shares.Add(new PartyAdenaShare(eligible[i], amounts[i]));
            }
        }

        return shares;
    }
}
