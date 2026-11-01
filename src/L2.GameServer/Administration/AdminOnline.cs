#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminOnline.java (the counts of the characters online) (MIT, Copyright
// (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Text;
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;
using L2.GameServer.Zones;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//online</c> reports how many characters are online, how many are in a peace zone, in an instance or in combat. The report is one page, because the port has
/// no system-message packet to send the reference's lines with.
/// </summary>
/// <remarks>
/// The reference also counts the offline traders and the distinct IP addresses. The port has no offline trade and keeps no connection address in the character,
/// so those two lines say so. A character is in combat when it is attacking or in a PvP zone; the reference's attack-stance task is not ported.
/// </remarks>
public sealed class AdminOnline(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_online"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var total = 0;
        var peace = 0;
        var instanced = 0;
        var combat = 0;
        foreach (var character in world.Players.ToList())
        {
            total++;
            if (character.IsInsideZone(ZoneId.Peace))
            {
                peace++;
            }

            if (character.InstanceId != WorldRegistry.UniverseInstanceId)
            {
                instanced++;
            }

            if (character.IsAttackingNow || character.IsInsideZone(ZoneId.Pvp) || character.IsInsideZone(ZoneId.Siege))
            {
                combat++;
            }
        }

        var page = new StringBuilder("<html><body><center><font color=\"LEVEL\">Online Player Report</font></center><br>")
            .Append("<table width=260><tr><td>Total count:</td><td>").Append(total).Append("</td></tr>")
            .Append("<tr><td>Total online:</td><td>").Append(total).Append("</td></tr>")
            .Append("<tr><td>Total offline trade:</td><td>not tracked</td></tr>")
            .Append("<tr><td>Unique IPs:</td><td>not tracked</td></tr>")
            .Append("<tr><td>In peace zone:</td><td>").Append(peace).Append("</td></tr>")
            .Append("<tr><td>Not in peace zone:</td><td>").Append(total - peace).Append("</td></tr>")
            .Append("<tr><td>In instances:</td><td>").Append(instanced).Append("</td></tr>")
            .Append("<tr><td>In combat:</td><td>").Append(combat).Append("</td></tr></table><br>")
            .Append("<button value=\"Back\" action=\"bypass admin_admin\" width=45 height=21 back=\"L2UI_ct1.button_df\" fore=\"L2UI_ct1.button_df\">")
            .Append("</center></body></html>");

        player.Notifier?.SendHtml(page.ToString());
        return true;
    }
}
