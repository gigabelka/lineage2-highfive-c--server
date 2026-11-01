#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/PlayerConfig.java (the buff limits, the effect tick ratio, the abnormal state success rates, and the skill duration and reuse lists) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Skills;

/// <summary>
/// The settings of the skills and effects, from <c>Player.ini</c>: the buff limits, the length of an effect tick, the success rates an abnormal state
/// can have, and the per-skill duration and reuse overrides. The overrides are empty when their switch is off, so a skill reads them without a check.
/// </summary>
/// <param name="MaxBuffAmount">The buffs a creature can have, before a passive raises the limit.</param>
/// <param name="MaxTriggeredBuffAmount">The triggered buffs a creature can have.</param>
/// <param name="MaxDanceAmount">The dances and songs a creature can have.</param>
/// <param name="EffectTickRatio">The length of one effect tick, in milliseconds. A datapack's <c>ticks</c> is a count of these.</param>
/// <param name="MinAbnormalStateSuccessRate">The lowest chance, in per cent, an abnormal state can have.</param>
/// <param name="MaxAbnormalStateSuccessRate">The highest chance, in per cent, an abnormal state can have.</param>
/// <param name="DurationOverrides">The abnormal time of a skill, in seconds, by skill id, when the datapack's time is to be replaced.</param>
/// <param name="ReuseOverrides">The reuse delay of a skill, in milliseconds as the datapack writes it, by skill id.</param>
public sealed record SkillSettings(
    int MaxBuffAmount,
    int MaxTriggeredBuffAmount,
    int MaxDanceAmount,
    long EffectTickRatio,
    int MinAbnormalStateSuccessRate,
    int MaxAbnormalStateSuccessRate,
    IReadOnlyDictionary<int, int> DurationOverrides,
    IReadOnlyDictionary<int, int> ReuseOverrides)
{
    /// <summary>Reads the settings from <c>Player.ini</c>.</summary>
    /// <exception cref="InvalidDataException">A skill list of the file is not a list of <c>id,value</c> pairs.</exception>
    public static SkillSettings From(IniConfigReader player)
    {
        var durations = player.GetBool("EnableModifySkillDuration", false)
            ? ParseOverrides(player, "SkillDurationList")
            : new Dictionary<int, int>();
        var reuses = player.GetBool("EnableModifySkillReuse", false)
            ? ParseOverrides(player, "SkillReuseList")
            : new Dictionary<int, int>();
        return new SkillSettings(
            MaxBuffAmount: player.GetInt("MaxBuffAmount", 20),
            MaxTriggeredBuffAmount: player.GetInt("MaxTriggeredBuffAmount", 12),
            MaxDanceAmount: player.GetInt("MaxDanceAmount", 12),
            EffectTickRatio: player.GetLong("EffectTickRatio", 666),
            MinAbnormalStateSuccessRate: player.GetInt("MinAbnormalStateSuccessRate", 10),
            MaxAbnormalStateSuccessRate: player.GetInt("MaxAbnormalStateSuccessRate", 90),
            DurationOverrides: durations,
            ReuseOverrides: reuses);
    }

    /// <summary>Reads a list of <c>id,value</c> pairs separated by semicolons, such as <c>264,3660;265,3660</c>. An empty entry is skipped.</summary>
    private static Dictionary<int, int> ParseOverrides(IniConfigReader player, string key)
    {
        var overrides = new Dictionary<int, int>();
        foreach (var entry in player.GetString(key, string.Empty).Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = entry.Split(',', StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !int.TryParse(pair[0], out var id) || !int.TryParse(pair[1], out var value))
            {
                throw new InvalidDataException($"{key} entry '{entry}' is not an id,value pair.");
            }

            overrides[id] = value;
        }

        return overrides;
    }
}
