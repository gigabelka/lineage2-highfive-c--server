#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminHtml.java (the two command names and their usage) (MIT, Copyright
// (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// Shows a page of <c>data/html/admin/</c>: <c>//html path</c> and <c>//loadhtml path</c>. The reference keeps the pages in a cache, so its second command
/// reloads one; the port reads every page from disk, so the two are the same command.
/// </summary>
public sealed class AdminHtmlCommand(AdminHtml html) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_html", "admin_loadhtml"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0)
        {
            AdminCommands.Message(player, $"Usage: //{AdminCommands.WithoutPrefix(token)} <path>");
            return false;
        }

        try
        {
            html.Show(player, arguments[0]);
            return true;
        }
        catch (ArgumentException exception)
        {
            AdminCommands.Message(player, exception.Message);
            return false;
        }
    }
}
