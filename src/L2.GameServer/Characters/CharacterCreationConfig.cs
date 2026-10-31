#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/ServerConfig.java (CnameTemplate), config/PlayerConfig.java (ForbiddenNames, EnableVitality and StartingVitalityPoints), config/custom/AllowedPlayerRacesConfig.java and config/custom/StartingTitleConfig.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;
using L2.GameServer.Data;

namespace L2.GameServer.Characters;

/// <summary>
/// What character creation reads from the configuration: the name rules, the races that may be created, the starting vitality and the starting
/// title. The number of characters per account is read by the client side, from <c>CharMaxNumber</c>.
/// </summary>
/// <param name="NameTemplate">The pattern a name must match in full, from <c>CnameTemplate</c> of <c>GameServer.ini</c>.</param>
/// <param name="ForbiddenNames">The words a name may not contain, ignoring case. Empty entries are dropped.</param>
/// <param name="AllowedRaces">The races a character may be created in. Kamael is never in it: the race is not ported.</param>
/// <param name="StartingVitalityPoints">The vitality a new character gets, or 0 when the vitality system is off.</param>
/// <param name="StartingTitle">The title a new character gets: empty unless <c>EnableStartingTitle</c> is set.</param>
public sealed record CharacterCreationConfig(
    string NameTemplate,
    IReadOnlyList<string> ForbiddenNames,
    IReadOnlySet<Race> AllowedRaces,
    int StartingVitalityPoints,
    string StartingTitle)
{
    /// <summary>The most vitality a character can hold, the last value of the reference's vitality levels.</summary>
    public const int MaxVitalityPoints = 20_000;

    /// <param name="gameServer"><c>GameServer.ini</c>.</param>
    /// <param name="player"><c>Player.ini</c>.</param>
    /// <param name="races"><c>Custom/AllowedPlayerRaces.ini</c>.</param>
    /// <param name="startingTitle"><c>Custom/StartingTitle.ini</c>.</param>
    public static CharacterCreationConfig From(IniConfigReader gameServer, IniConfigReader player, IniConfigReader races, IniConfigReader startingTitle) => new(
        NameTemplate: gameServer.GetString("CnameTemplate", ".*"),
        ForbiddenNames: player.GetString("ForbiddenNames", string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries),
        AllowedRaces: AllowedRacesFrom(races),
        StartingVitalityPoints: player.GetBool("EnableVitality", true)
            ? Math.Min(player.GetInt("StartingVitalityPoints", 0), MaxVitalityPoints)
            : 0,
        StartingTitle: startingTitle.GetBool("EnableStartingTitle", false)
            ? startingTitle.GetString("StartingTitle", string.Empty)
            : string.Empty);

    private static HashSet<Race> AllowedRacesFrom(IniConfigReader races)
    {
        var allowed = new HashSet<Race>();
        Allow(races, "AllowHuman", Race.Human, allowed);
        Allow(races, "AllowElf", Race.Elf, allowed);
        Allow(races, "AllowDarkElf", Race.DarkElf, allowed);
        Allow(races, "AllowOrc", Race.Orc, allowed);
        Allow(races, "AllowDwarf", Race.Dwarf, allowed);
        return allowed;
    }

    private static void Allow(IniConfigReader races, string key, Race race, HashSet<Race> allowed)
    {
        if (races.GetBool(key, true))
        {
            allowed.Add(race);
        }
    }
}
