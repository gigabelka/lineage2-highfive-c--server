// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/time/TimeUtil.java (parseDuration) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Text.RegularExpressions;

namespace L2.Commons.Time;

/// <summary>
/// Parses durations written as a whole number followed by a unit, e.g. <c>30sec</c>, <c>5min</c>,
/// <c>2hour</c>, <c>1week</c>. This is the reference server's <c>TimeUtil.parseDuration</c>: no
/// whitespace, no decimals, no milliseconds. A month is 30 days and a year is 365 days.
/// </summary>
public static partial class DurationParser
{
    public static bool TryParse(string text, out TimeSpan duration)
    {
        duration = default;
        var match = Pattern().Match(text);
        if (!match.Success
            || !long.TryParse(match.Groups["amount"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
        {
            return false;
        }

        try
        {
            switch (match.Groups["unit"].Value.ToLowerInvariant())
            {
                case "sec" or "secs":
                    duration = TimeSpan.FromSeconds(amount);
                    return true;
                case "min" or "mins":
                    duration = TimeSpan.FromMinutes(amount);
                    return true;
                case "hour" or "hours":
                    duration = TimeSpan.FromHours(amount);
                    return true;
                case "day" or "days":
                    duration = TimeSpan.FromDays(amount);
                    return true;
                case "week" or "weeks":
                    duration = TimeSpan.FromDays(checked(amount * 7));
                    return true;
                case "month" or "months":
                    duration = TimeSpan.FromDays(checked(amount * 30));
                    return true;
                case "year" or "years":
                    duration = TimeSpan.FromDays(checked(amount * 365));
                    return true;
                default:
                    return false;
            }
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    // [0-9] rather than \d: \d also matches non-ASCII digits, which the reference parser rejects.
    [GeneratedRegex("^(?<amount>[0-9]+)(?<unit>[a-zA-Z]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
