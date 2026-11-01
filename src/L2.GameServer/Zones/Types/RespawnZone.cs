#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/RespawnZone.java (the respawn point of each race) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Zones;

/// <summary>
/// A zone that names a respawn point for each race that dies inside it. The points are read and kept, and the zone has no effect on its creatures. The
/// port's respawn does not read them: the sandbox point of <c>Custom/Sandbox.ini</c> is the respawn of every character whatever its race (PLAN.md, M3d),
/// so a death inside one of these zones still returns the character to the sandbox point.
/// </summary>
public sealed class RespawnZone(int id, ZoneForm form) : ZoneType(id, form)
{
    private readonly Dictionary<string, string> _racePoints = [];

    /// <summary>The respawn point of each race, keyed by the race name the datapack writes, such as <c>DARK_ELF</c>.</summary>
    public IReadOnlyDictionary<string, string> RacePoints => _racePoints;

    /// <summary>Adds the respawn point of one race. A later point for the same race replaces the earlier one.</summary>
    /// <param name="race">The race name of the datapack, such as <c>HUMAN</c>.</param>
    /// <param name="point">The name of the point.</param>
    public void AddRacePoint(string race, string point) => _racePoints[race] = point;
}
