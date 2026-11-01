#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminZone.java (the zone page and the flags a character holds) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Text;
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;
using L2.GameServer.Zones;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//zone_check</c> shows the zone flags the administrator holds and the zones whose shape holds the administrator's point. The page is the reference's
/// <c>zone.htm</c>.
/// </summary>
/// <remarks>
/// The reference's page also draws the zones with debug items and clears them, and prints the map region, the geo region and the closest town. The port has no
/// debug items and no map-region table, so only the flags and the list of zones are shown; the difference is recorded in <c>docs/administration.md</c>.
/// </remarks>
public sealed class AdminZone(WorldRegistry world, AdminHtml html) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_zone_check"];

    private static readonly (string Placeholder, ZoneId Zone)[] Flags =
    [
        ("%PEACE%", ZoneId.Peace),
        ("%PVP%", ZoneId.Pvp),
        ("%SIEGE%", ZoneId.Siege),
        ("%TOWN%", ZoneId.Town),
        ("%CASTLE%", ZoneId.Castle),
        ("%FORT%", ZoneId.Fort),
        ("%HQ%", ZoneId.Hq),
        ("%CLANHALL%", ZoneId.ClanHall),
        ("%LAND%", ZoneId.Landing),
        ("%NOLAND%", ZoneId.NoLanding),
        ("%NOSUMMON%", ZoneId.NoSummonFriend),
        ("%WATER%", ZoneId.Water),
        ("%SWAMP%", ZoneId.Swamp),
        ("%DANGER%", ZoneId.DangerArea),
        ("%NOSTORE%", ZoneId.NoStore),
        ("%SCRIPT%", ZoneId.Script),
    ];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var values = Flags.ToDictionary(
            flag => flag.Placeholder,
            flag => player.IsInsideZone(flag.Zone) ? "<font color=\"LEVEL\">YES</font>" : "NO");

        var zones = new StringBuilder();
        foreach (var zone in world.Zones.All.Where(zone => zone.Enabled && zone.Form.IsInside(player.X, player.Y, player.Z)))
        {
            zones.Append(string.IsNullOrEmpty(zone.Name) ? zone.Id.ToString(CultureInfo.InvariantCulture) : zone.Name)
                .Append(" (")
                .Append(zone.Id)
                .Append(")<br1>");
        }

        values["%ZLIST%"] = zones.Length == 0 ? "No zone holds this point." : zones.ToString();
        html.Show(player, "zone.htm", values);
        return true;
    }
}
