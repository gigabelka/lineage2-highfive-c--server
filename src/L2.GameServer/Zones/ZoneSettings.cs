#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/GeneralConfig.java (PEACE_ZONE_MODE) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Zones;

/// <summary>
/// The settings the zones read: the peace mode of <c>General.ini</c>. Mode 0 gives the peace and no-PvP flags to the zones that have them. Mode 1 gives
/// them except during a siege, which the port has no siege for, so it acts as mode 0. Mode 2 gives neither flag.
/// </summary>
/// <param name="PeaceZoneMode">The peace mode, 0, 1 or 2.</param>
public sealed record ZoneSettings(int PeaceZoneMode)
{
    /// <summary>The mode in which the peace and no-PvP flags are not set at all.</summary>
    public const int NoPeaceFlags = 2;

    /// <param name="general"><c>General.ini</c>.</param>
    public static ZoneSettings From(IniConfigReader general) => new(general.GetInt("PeaceZoneMode", 0));
}
