#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminAdmin.java (showMainPage and the seven menu slots) (MIT, Copyright
// (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// The administrative menus: <c>//admin</c> and <c>//admin1</c> to <c>//admin7</c> open the main, game, effects, server, mods, character and GM pages. The
/// pages are the reference's HTML files under <c>data/html/admin/</c>; a menu link that names a command M12b has not ported yet is answered as a missing
/// command until that milestone closes the menu.
/// </summary>
public sealed class AdminAdmin(AdminHtml html) : IAdminCommandHandler
{
    private const string Prefix = "admin_admin";

    private static readonly string[] CommandNames =
    [
        Prefix,
        Prefix + "1",
        Prefix + "2",
        Prefix + "3",
        Prefix + "4",
        Prefix + "5",
        Prefix + "6",
        Prefix + "7",
    ];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, _) = AdminCommands.Split(command);
        var mode = 0;
        if (token.Length > Prefix.Length && !int.TryParse(token[Prefix.Length..], out mode))
        {
            mode = 0;
        }

        var page = mode switch
        {
            2 => "game_menu.htm",
            3 => "effects_menu.htm",
            4 => "server_menu.htm",
            5 => "mods_menu.htm",
            6 => "char_menu.htm",
            7 => "gm_menu.htm",
            _ => "main_menu.htm",
        };
        html.Show(player, page);
        return true;
    }
}
