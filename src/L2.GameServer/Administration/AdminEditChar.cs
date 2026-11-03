#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminEditChar.java (the information pages, the list of the characters
// online, the search, the karma, the PK and PVP counts, the title and the three vitals) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Text;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// The character pages of the administrator: <c>//current_player</c> and <c>//character_info [name]</c> show a character, <c>//character_list</c> and
/// <c>//show_characters page</c> list those online, <c>//find_character text</c> searches them, and <c>//edit_character</c> opens the editor. The editor's
/// commands change the karma, the PK and PVP counts, the title and the three vitals.
/// </summary>
/// <remarks>
/// The reference's page shows the clan, the IP, the hardware id, the protocol revision and whether the character is noble. The port has no clan, keeps no
/// connection in the character and has no nobility, so those fields say <c>None</c>, <c>N/A</c>, <c>Unknown</c> and <c>No</c>. The reference also changes the
/// name, the class, the sex and the colours, and finds the characters of an IP or an account; those depend on state the port does not have, and are recorded
/// as not served in <c>docs/administration.md</c>.
/// </remarks>
public sealed class AdminEditChar(WorldRegistry world, AdminHtml html) : IAdminCommandHandler
{
    /// <summary>The number of characters one page lists.</summary>
    private const int PageSize = 20;

    private static readonly string[] CommandNames =
    [
        "admin_current_player",
        "admin_character_info",
        "admin_character_list",
        "admin_show_characters",
        "admin_find_character",
        "admin_edit_character",
        "admin_nokarma",
        "admin_setkarma",
        "admin_setpk",
        "admin_setpvp",
        "admin_settitle",
        "admin_set_hp",
        "admin_set_mp",
        "admin_set_cp",
    ];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        return token.ToLowerInvariant() switch
        {
            "admin_current_player" => Show(player, player, "charinfo.htm"),
            "admin_character_info" => CharacterInfo(player, arguments),
            "admin_character_list" => ListCharacters(player, 0),
            "admin_show_characters" => ListCharacters(player, PageOf(arguments)),
            "admin_find_character" => FindCharacter(player, arguments),
            "admin_edit_character" => EditCharacter(player, arguments),
            "admin_nokarma" => SetKarma(player, 0),
            "admin_setkarma" => SetNumber(player, arguments, "setkarma", value => SetKarma(player, value)),
            "admin_setpk" => SetNumber(player, arguments, "setpk", value => SetPk(player, value)),
            "admin_setpvp" => SetNumber(player, arguments, "setpvp", value => SetPvp(player, value)),
            "admin_settitle" => SetTitle(player, arguments),
            "admin_set_hp" => SetVital(player, arguments, "set_hp", Vital.Hp),
            "admin_set_mp" => SetVital(player, arguments, "set_mp", Vital.Mp),
            "admin_set_cp" => SetVital(player, arguments, "set_cp", Vital.Cp),
            _ => false,
        };
    }

    private bool CharacterInfo(Player admin, string[] arguments)
    {
        var target = arguments.Length > 0 ? world.FindPlayer(arguments[0]) : admin.Target as Player;
        if (target is null)
        {
            AdminCommands.Message(admin, "There is no such character online.");
            return false;
        }

        admin.SelectTarget(target);
        return Show(admin, target, "charinfo.htm");
    }

    private bool EditCharacter(Player admin, string[] arguments)
    {
        var target = arguments.Length > 0 ? world.FindPlayer(arguments[0]) : admin.Target as Player;
        if (target is null)
        {
            AdminCommands.Message(admin, "There is no such character online.");
            return false;
        }

        admin.SelectTarget(target);
        return Show(admin, target, "charedit.htm");
    }

    /// <summary>The list of the characters online, a page at a time. A link opens the information page of a character.</summary>
    private bool ListCharacters(Player admin, int requestedPage)
    {
        var players = world.Players.OrderBy(character => character.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var pages = Math.Max(1, (players.Count + PageSize - 1) / PageSize);
        var page = Math.Clamp(requestedPage, 0, pages - 1);

        var rows = new StringBuilder();
        foreach (var character in players.Skip(page * PageSize).Take(PageSize))
        {
            rows.Append("<tr><td width=100><a action=\"bypass -h admin_character_info ")
                .Append(AdminCommands.EscapeHtml(character.Name))
                .Append("\">")
                .Append(AdminCommands.EscapeHtml(character.Name))
                .Append("</a></td><td width=130>")
                .Append(AdminCommands.EscapeHtml(PlayerClasses.Get(character.ClassId).Name))
                .Append("</td><td width=40>")
                .Append(character.Level)
                .Append("</td></tr>");
        }

        var tabs = new StringBuilder();
        for (var index = 0; index < pages; index++)
        {
            tabs.Append("<td><a action=\"bypass -h admin_show_characters ")
                .Append(index)
                .Append("\">Page ")
                .Append(index + 1)
                .Append("</a></td>");
        }

        html.Show(
            admin,
            "charlist.htm",
            new Dictionary<string, string>
            {
                ["%players%"] = players.Count == 0 ? "<tr><td>No character is online.</td></tr>" : rows.ToString(),
                ["%pages%"] = pages <= 1 ? string.Empty : $"<table><tr>{tabs}</tr></table>",
            });
        return true;
    }

    /// <summary>The characters whose name holds the text, as the reference's search does.</summary>
    private bool FindCharacter(Player admin, string[] arguments)
    {
        if (arguments.Length == 0)
        {
            AdminCommands.Message(admin, "Usage: //find_character <text>");
            return false;
        }

        var text = string.Join(' ', arguments);
        var found = world.Players
            .Where(character => character.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(character => character.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var rows = new StringBuilder();
        foreach (var character in found)
        {
            rows.Append("<tr><td width=100><a action=\"bypass -h admin_character_info ")
                .Append(AdminCommands.EscapeHtml(character.Name))
                .Append("\">")
                .Append(AdminCommands.EscapeHtml(character.Name))
                .Append("</a></td><td width=130>")
                .Append(AdminCommands.EscapeHtml(PlayerClasses.Get(character.ClassId).Name))
                .Append("</td><td width=40>")
                .Append(character.Level)
                .Append("</td></tr>");
        }

        html.Show(
            admin,
            "charfind.htm",
            new Dictionary<string, string>
            {
                ["%results%"] = found.Count == 0 ? "<tr><td>No character was found.</td></tr>" : rows.ToString(),
                ["%number%"] = found.Count.ToString(CultureInfo.InvariantCulture),
                ["%end%"] = text,
            });
        return true;
    }

    /// <summary>Shows an information page of a character with every field the page asks for.</summary>
    private bool Show(Player admin, Player target, string page)
    {
        var maxLoad = Math.Max(1, target.MaxLoad);
        var percent = (double)target.Inventory.Weight / maxLoad * 100;
        var values = new Dictionary<string, string>
        {
            ["%name%"] = AdminCommands.EscapeHtml(target.Name),
            ["%level%"] = target.Level.ToString(CultureInfo.InvariantCulture),
            ["%xp%"] = target.Exp.ToString(CultureInfo.InvariantCulture),
            ["%sp%"] = target.Sp.ToString(CultureInfo.InvariantCulture),
            ["%class%"] = AdminCommands.EscapeHtml(PlayerClasses.Get(target.ClassId).Name),
            ["%baseclass%"] = AdminCommands.EscapeHtml(PlayerClasses.Get(target.BaseClassId).Name),
            ["%x%"] = target.X.ToString(CultureInfo.InvariantCulture),
            ["%y%"] = target.Y.ToString(CultureInfo.InvariantCulture),
            ["%z%"] = target.Z.ToString(CultureInfo.InvariantCulture),
            ["%heading%"] = target.Heading.ToString(CultureInfo.InvariantCulture),
            ["%currenthp%"] = ((int)target.CurrentHp).ToString(CultureInfo.InvariantCulture),
            ["%maxhp%"] = target.MaxHp.ToString(CultureInfo.InvariantCulture),
            ["%currentmp%"] = ((int)target.CurrentMp).ToString(CultureInfo.InvariantCulture),
            ["%maxmp%"] = target.MaxMp.ToString(CultureInfo.InvariantCulture),
            ["%currentcp%"] = ((int)target.CurrentCp).ToString(CultureInfo.InvariantCulture),
            ["%maxcp%"] = target.MaxCp.ToString(CultureInfo.InvariantCulture),
            ["%karma%"] = target.Karma.ToString(CultureInfo.InvariantCulture),
            ["%pkkills%"] = target.PkKills.ToString(CultureInfo.InvariantCulture),
            ["%pvpkills%"] = target.PvpKills.ToString(CultureInfo.InvariantCulture),
            ["%currentload%"] = target.Inventory.Weight.ToString(CultureInfo.InvariantCulture),
            ["%maxload%"] = maxLoad.ToString(CultureInfo.InvariantCulture),
            ["%percent%"] = percent.ToString("0.00", CultureInfo.InvariantCulture),
            ["%access%"] = target.AccessLevel.ToString(CultureInfo.InvariantCulture),
            ["%account%"] = AdminCommands.EscapeHtml(target.AccountName),
            ["%ip%"] = "N/A",
            ["%protocol%"] = "N/A",
            ["%hwid%"] = "Unknown",
            ["%ai%"] = "Player",
            ["%autoplay%"] = string.Empty,
            ["%inst%"] = string.Empty,
            ["%noblesse%"] = "No",
            ["%clan%"] = "None",
            ["%pvpflag%"] = "0",
            ["%patk%"] = ((int)target.PAtk(null)).ToString(CultureInfo.InvariantCulture),
            ["%matk%"] = ((int)target.MAtk(null, null)).ToString(CultureInfo.InvariantCulture),
            ["%pdef%"] = ((int)target.PDef(null)).ToString(CultureInfo.InvariantCulture),
            ["%mdef%"] = ((int)target.MDef(null, null)).ToString(CultureInfo.InvariantCulture),
            ["%accuracy%"] = target.Accuracy.ToString(CultureInfo.InvariantCulture),
            ["%evasion%"] = target.EvasionRate(null).ToString(CultureInfo.InvariantCulture),
            ["%critical%"] = target.CriticalHit(null, null).ToString(CultureInfo.InvariantCulture),
            ["%runspeed%"] = ((int)target.RunSpeed).ToString(CultureInfo.InvariantCulture),
            ["%patkspd%"] = ((int)target.PAtkSpd).ToString(CultureInfo.InvariantCulture),
            ["%matkspd%"] = target.MAtkSpd.ToString(CultureInfo.InvariantCulture),
        };

        html.Show(admin, page, values);
        return true;
    }

    private static bool SetKarma(Player admin, int karma)
    {
        if (karma < 0)
        {
            AdminCommands.Message(admin, "The karma must be zero or more.");
            return false;
        }

        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        var old = target.Karma;
        target.Karma = karma;
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(admin, $"Changed the karma of {target.Name} from {old} to {karma}.");
        AdminCommands.Message(target, $"An administrator changed your karma to {karma}.");
        return true;
    }

    private static bool SetPk(Player admin, int value)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        target.PkKills = Math.Max(0, value);
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(admin, $"Changed the PK count of {target.Name} to {target.PkKills}.");
        AdminCommands.Message(target, $"An administrator changed your PK count to {target.PkKills}.");
        return true;
    }

    private static bool SetPvp(Player admin, int value)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        target.PvpKills = Math.Max(0, value);
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(admin, $"Changed the PVP count of {target.Name} to {target.PvpKills}.");
        AdminCommands.Message(target, $"An administrator changed your PVP count to {target.PvpKills}.");
        return true;
    }

    private static bool SetTitle(Player admin, string[] arguments)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        if (arguments.Length == 0)
        {
            AdminCommands.Message(admin, "You need to specify the new title.");
            return false;
        }

        target.Title = string.Join(' ', arguments);
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(admin, $"Changed the title of {target.Name} to \"{target.Title}\".");
        AdminCommands.Message(target, "An administrator changed your title.");
        return true;
    }

    /// <summary>Reads a whole number and runs the setter with it.</summary>
    private static bool SetNumber(Player admin, string[] arguments, string command, Action<int> setter)
    {
        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var value))
        {
            AdminCommands.Message(admin, $"Usage: //{command} <number>");
            return false;
        }

        setter(value);
        return true;
    }

    /// <summary>Sets one of the three vitals of the targeted creature, clamped to its maximum.</summary>
    private static bool SetVital(Player admin, string[] arguments, string command, Vital vital)
    {
        if (admin.Target is not Creature target)
        {
            AdminCommands.Message(admin, "You must target a creature.");
            return false;
        }

        if (arguments.Length == 0 || !double.TryParse(arguments[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || value < 0)
        {
            AdminCommands.Message(admin, $"Usage: //{command} <value>");
            return false;
        }

        switch (vital)
        {
            case Vital.Hp:
                target.CurrentHp = Math.Min(value, target.MaxHp);
                break;
            case Vital.Mp:
                target.CurrentMp = Math.Min(value, target.MaxMp);
                break;
            default:
                target.CurrentCp = Math.Min(value, target.MaxCp);
                break;
        }

        if (target is Player character)
        {
            character.Notifier?.SendUserInfo();
        }

        AdminCommands.Message(admin, $"Set {vital} of {target.Name} to {value}.");
        return true;
    }

    private static int PageOf(string[] arguments) =>
        arguments.Length > 0 && int.TryParse(arguments[0].Replace("page=", string.Empty, StringComparison.OrdinalIgnoreCase), out var page) ? page : 0;

    /// <summary>Which of the three vitals a command sets.</summary>
    private enum Vital
    {
        Hp,
        Mp,
        Cp,
    }
}
