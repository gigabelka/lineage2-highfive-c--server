#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/PlayerConfig.java (the party range, the leader rule and the experience cutoff) and java/org/l2jmobius/gameserver/config/RatesConfig.java (the party rates) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Groups;

/// <summary>A range of level differences, both ends included. The cutoff of <see cref="PartyExpType.HighFive"/> reads its gaps as these.</summary>
public readonly record struct LevelGap(int From, int To);

/// <summary>
/// The party settings, from <c>Player.ini</c> and <c>Rates.ini</c>: the range in which a member shares a kill, the leader rule, the experience
/// cutoff and the party rates. The gap list and the percentage list have the same length, and <see cref="From"/> refuses a file where they differ.
/// </summary>
/// <param name="AltPartyRange">The range, in units, in which a member shares a kill or a drop. The collision radii are added to it.</param>
/// <param name="AltLeavePartyLeader">When true, a leader who leaves hands the party to the next member instead of dispersing it.</param>
/// <param name="XpCutoffMethod">How the experience of a member far below the top level is cut off.</param>
/// <param name="XpCutoffPercent">The threshold of <see cref="PartyExpType.Percentage"/>, in per cent.</param>
/// <param name="XpCutoffLevel">The level difference of <see cref="PartyExpType.Level"/> beyond which a member is cut off.</param>
/// <param name="XpCutoffGaps">The level gaps of <see cref="PartyExpType.HighFive"/>.</param>
/// <param name="XpCutoffGapPercents">The share, in per cent, of the member in each gap.</param>
/// <param name="RatePartyXp">The multiplier of the party experience, for a party of two or more.</param>
/// <param name="RatePartySp">The multiplier of the party SP, for a party of two or more.</param>
public sealed record PartySettings(
    int AltPartyRange,
    bool AltLeavePartyLeader,
    PartyExpType XpCutoffMethod,
    double XpCutoffPercent,
    int XpCutoffLevel,
    IReadOnlyList<LevelGap> XpCutoffGaps,
    IReadOnlyList<int> XpCutoffGapPercents,
    double RatePartyXp,
    double RatePartySp)
{
    /// <summary>Reads the settings. The defaults are the reference's.</summary>
    /// <exception cref="InvalidDataException">A value is not what its setting takes, or the gaps and their percentages differ in count.</exception>
    public static PartySettings From(IniConfigReader player, IniConfigReader rates)
    {
        var gaps = ParseGaps(player.GetString("PartyXpCutoffGaps", "0,9;10,14;15,99"));
        var percents = ParsePercents(player.GetString("PartyXpCutoffGapPercent", "100;30;0"));
        if (gaps.Count != percents.Count)
        {
            throw new InvalidDataException($"PartyXpCutoffGaps lists {gaps.Count} gaps and PartyXpCutoffGapPercent lists {percents.Count} percentages.");
        }

        return new PartySettings(
            AltPartyRange: player.GetInt("AltPartyRange", 1500),
            AltLeavePartyLeader: player.GetBool("AltLeavePartyLeader", false),
            XpCutoffMethod: ParseMethod(player.GetString("PartyXpCutoffMethod", "LEVEL")),
            XpCutoffPercent: player.GetDouble("PartyXpCutoffPercent", 3),
            XpCutoffLevel: player.GetInt("PartyXpCutoffLevel", 20),
            XpCutoffGaps: gaps,
            XpCutoffGapPercents: percents,
            RatePartyXp: rates.GetDouble("RatePartyXp", 1),
            RatePartySp: rates.GetDouble("RatePartySp", 1));
    }

    private static PartyExpType ParseMethod(string value) =>
        Enum.TryParse<PartyExpType>(value, ignoreCase: true, out var method)
            ? method
            : throw new InvalidDataException($"PartyXpCutoffMethod '{value}' is not a cutoff method.");

    /// <summary>Reads <c>from,to</c> pairs separated by semicolons, such as <c>0,9;10,14</c>.</summary>
    private static List<LevelGap> ParseGaps(string value)
    {
        var gaps = new List<LevelGap>();
        foreach (var entry in Split(value))
        {
            var pair = entry.Split(',', StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !int.TryParse(pair[0], out var from) || !int.TryParse(pair[1], out var to))
            {
                throw new InvalidDataException($"PartyXpCutoffGaps entry '{entry}' is not a from,to pair.");
            }

            gaps.Add(new LevelGap(from, to));
        }

        return gaps;
    }

    /// <summary>Reads whole percentages separated by semicolons, such as <c>100;30;0</c>.</summary>
    private static List<int> ParsePercents(string value)
    {
        var percents = new List<int>();
        foreach (var entry in Split(value))
        {
            if (!int.TryParse(entry, out var percent))
            {
                throw new InvalidDataException($"PartyXpCutoffGapPercent entry '{entry}' is not a whole number.");
            }

            percents.Add(percent);
        }

        return percents;
    }

    private static string[] Split(string value) =>
        value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
