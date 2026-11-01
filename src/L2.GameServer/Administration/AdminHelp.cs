#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminHelp.java (the help page and the paged list of the declared
// commands) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Text;
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// The help pages: <c>//help</c> opens the reference's help page, and <c>//commands [page]</c> lists the commands the file declares, ten to a page. The
/// page is the reference's <c>help/commands.htm</c>, whose <c>%list%</c> and <c>%pages%</c> the handler fills.
/// </summary>
public sealed class AdminHelp(AdminData data, AdminHtml html) : IAdminCommandHandler
{
    private const int PageSize = 10;

    private static readonly string[] CommandNames = ["admin_help", "admin_commands"];

    private const string Buttons =
        "width=40 height=15 back=\"L2UI_CT1.Button_DF_Down\" fore=\"L2UI_CT1.Button_DF\"";

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        if (string.Equals(token, "admin_help", StringComparison.OrdinalIgnoreCase))
        {
            html.Show(player, "help.htm");
            return true;
        }

        ShowCommands(player, PageOf(arguments));
        return true;
    }

    private void ShowCommands(Player player, int requestedPage)
    {
        var rights = data.Rights.Values.OrderBy(right => right.Command, StringComparer.OrdinalIgnoreCase).ToList();
        var pages = Math.Max(1, (rights.Count + PageSize - 1) / PageSize);
        var page = Math.Clamp(requestedPage, 1, pages);

        var list = new StringBuilder();
        foreach (var right in rights.Skip((page - 1) * PageSize).Take(PageSize))
        {
            list.Append("<tr><td><a action=\"bypass -h ")
                .Append(right.Command)
                .Append("\">//")
                .Append(AdminCommands.WithoutPrefix(right.Command))
                .Append("</a></td><td>")
                .Append(Escape(right.Description))
                .Append("</td></tr>");
        }

        var pager = new StringBuilder();
        if (pages > 1)
        {
            if (page > 1)
            {
                pager.Append("<td><button value=\"Prev\" action=\"bypass -h admin_commands page=").Append(page - 1).Append("\" ").Append(Buttons).Append("></td>");
            }

            pager.Append("<td width=100><center>").Append(page).Append(" / ").Append(pages).Append("</center></td>");
            if (page < pages)
            {
                pager.Append("<td><button value=\"Next\" action=\"bypass -h admin_commands page=").Append(page + 1).Append("\" ").Append(Buttons).Append("></td>");
            }
        }

        html.Show(
            player,
            "help/commands.htm",
            new Dictionary<string, string>
            {
                ["%list%"] = list.ToString(),
                ["%pages%"] = pager.Length == 0 ? string.Empty : $"<table width=280><tr>{pager}</tr></table>",
            });
    }

    private static int PageOf(string[] arguments)
    {
        if (arguments.Length == 0)
        {
            return 1;
        }

        var text = arguments[0];
        var value = text.StartsWith("page=", StringComparison.OrdinalIgnoreCase) ? text["page=".Length..] : text;
        return int.TryParse(value, out var page) ? page : 1;
    }

    private static string Escape(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);
}
