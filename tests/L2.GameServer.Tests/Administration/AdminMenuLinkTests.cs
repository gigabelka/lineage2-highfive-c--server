using System.Text.RegularExpressions;
using FluentAssertions;
using L2.GameServer.Administration;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>
/// The exit check of M12b: every page of the administrative menu opens, every link sends a command a handler serves, and every page a link names exists. The
/// pages are the seven menus, the help page and the command list; a link that names no handler would reach the dispatcher's "does not exist" answer, which is a
/// dead link.
/// </summary>
public sealed partial class AdminMenuLinkTests
{
    /// <summary>The pages the menu opens: the seven menus, the help page and the page of the declared commands.</summary>
    private static readonly string[] MenuPages =
    [
        "main_menu.htm",
        "char_menu.htm",
        "game_menu.htm",
        "effects_menu.htm",
        "server_menu.htm",
        "mods_menu.htm",
        "gm_menu.htm",
        "help.htm",
        "help/commands.htm",
    ];

    [Fact]
    public void Every_page_of_the_menu_exists()
    {
        foreach (var page in MenuPages)
        {
            File.Exists(PagePath(page)).Should().BeTrue($"{page} is opened by the menu");
        }
    }

    [Fact]
    public void Every_link_of_the_menu_names_a_registered_handler()
    {
        using var fixture = AdminFixture.Create();
        var problems = new List<string>();
        foreach (var page in MenuPages)
        {
            foreach (var (command, arguments) in Links(File.ReadAllText(PagePath(page))))
            {
                if (command == "admin_html")
                {
                    if (arguments.Length == 0 || !File.Exists(PagePath(arguments[0])))
                    {
                        problems.Add($"{page}: admin_html names '{arguments}' but no such page exists");
                    }

                    continue;
                }

                if (!fixture.Registries.Admin.TryGet(command, out _))
                {
                    problems.Add($"{page}: '{command}' has no handler");
                }
            }
        }

        problems.Should().BeEmpty();
    }

    [Fact]
    public void The_menu_pages_do_not_open_a_page_the_port_does_not_have()
    {
        // The seven menu commands are mapped in AdminAdmin; a page it names must exist.
        string[] pages = ["main_menu.htm", "game_menu.htm", "effects_menu.htm", "server_menu.htm", "mods_menu.htm", "char_menu.htm", "gm_menu.htm"];
        pages.Should().OnlyContain(page => File.Exists(PagePath(page)));
    }

    /// <summary>Every <c>bypass</c> action of a page, as its command and its arguments.</summary>
    private static IEnumerable<(string Command, string[] Arguments)> Links(string html)
    {
        foreach (Match match in BypassRegex().Matches(html))
        {
            var text = match.Groups["action"].Value.Trim();
            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts[0].Equals("-h", StringComparison.Ordinal))
            {
                parts = parts[1..];
            }

            if (parts.Length == 0)
            {
                continue;
            }

            yield return (parts[0], parts[1..]);
        }
    }

    private static string PagePath(string page) =>
        Path.Combine(RepositoryPaths.DatapackRoot, "data", "html", "admin", page.Replace('/', Path.DirectorySeparatorChar));

    [GeneratedRegex("action=\"bypass(?: -h)? (?<action>[^\"]+)\"")]
    private static partial Regex BypassRegex();
}
