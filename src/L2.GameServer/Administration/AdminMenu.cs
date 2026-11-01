#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminMenu.java (the character management page and the commands behind its
// buttons) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// The character management page, <c>//char_manage</c>, and the commands its buttons send: a character is teleported to a point, recalled to the administrator,
/// recalled with its party, the administrator goes to it, it is killed, or it is kicked. The page is <c>charmanage.htm</c> of the reference.
/// </summary>
/// <remarks>
/// The reference's page also recalls a clan and bans and unbans a character. The port has no clan, and the ban is a punishment the port serves only through
/// <c>//ban_char</c>; those buttons are not on the page. The differences are recorded in <c>docs/administration.md</c>.
/// </remarks>
public sealed class AdminMenu(WorldRegistry world, AdminHtml html) : IAdminCommandHandler
{
    private static readonly string[] CommandNames =
    [
        "admin_char_manage",
        "admin_teleport_character_to_menu",
        "admin_recall_char_menu",
        "admin_recall_party_menu",
        "admin_goto_char_menu",
        "admin_kill_menu",
        "admin_kick_menu",
    ];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        return token.ToLowerInvariant() switch
        {
            "admin_char_manage" => ShowPage(player),
            "admin_teleport_character_to_menu" => TeleportCharacter(player, arguments),
            "admin_recall_char_menu" => RecallCharacter(player, arguments),
            "admin_recall_party_menu" => RecallParty(player, arguments),
            "admin_goto_char_menu" => GotoCharacter(player, arguments),
            "admin_kill_menu" => Kill(player),
            "admin_kick_menu" => Kick(player, arguments),
            _ => false,
        };
    }

    private bool ShowPage(Player admin)
    {
        html.Show(admin, "charmanage.htm");
        return true;
    }

    /// <summary>Moves a named character to a point, and shows the page again.</summary>
    private bool TeleportCharacter(Player admin, string[] arguments)
    {
        if (arguments.Length < 4 || !AdminCommands.TryParseCoordinates(arguments[1..], out var x, out var y, out var z))
        {
            AdminCommands.Message(admin, "Usage: //teleport_character_to_menu <name> <x> <y> <z>");
            return false;
        }

        if (world.FindPlayer(arguments[0]) is not { } target)
        {
            AdminCommands.Message(admin, "That character is not in the world.");
            return false;
        }

        try
        {
            target.TeleportTo(x, y, z);
            AdminCommands.Message(target, "An administrator teleported you.");
            AdminCommands.Message(admin, $"{target.Name} was teleported to {x} {y} {z}.");
        }
        catch (ArgumentOutOfRangeException)
        {
            AdminCommands.Message(admin, "That destination is outside the map.");
            return false;
        }

        return ShowPage(admin);
    }

    /// <summary>Moves a named character to the administrator, and shows the page again.</summary>
    private bool RecallCharacter(Player admin, string[] arguments)
    {
        if (arguments.Length == 0)
        {
            AdminCommands.Message(admin, "Usage: //recall_char_menu <name>");
            return false;
        }

        return Recall(admin, arguments[0]) && ShowPage(admin);
    }

    /// <summary>Moves every member of the named character's party to the administrator.</summary>
    private bool RecallParty(Player admin, string[] arguments)
    {
        if (arguments.Length == 0)
        {
            AdminCommands.Message(admin, "Usage: //recall_party_menu <name>");
            return false;
        }

        if (world.FindPlayer(arguments[0]) is not { } target)
        {
            AdminCommands.Message(admin, "That character is not in the world.");
            return false;
        }

        if (target.Party is not { } party)
        {
            AdminCommands.Message(admin, $"{target.Name} is not in a party; only that character is recalled.");
            Recall(admin, target.Name);
            return ShowPage(admin);
        }

        var recalled = 0;
        foreach (var member in party.Members)
        {
            if (Recall(admin, member.Name))
            {
                recalled++;
            }
        }

        AdminCommands.Message(admin, $"Recalled {recalled} member(s) of {party.Leader?.Name ?? target.Name}'s party.");
        return ShowPage(admin);
    }

    /// <summary>Moves the administrator to a named character, and shows the page again.</summary>
    private bool GotoCharacter(Player admin, string[] arguments)
    {
        if (arguments.Length == 0 || world.FindPlayer(arguments[0]) is not { } target)
        {
            AdminCommands.Message(admin, "That character is not in the world.");
            return false;
        }

        if (ReferenceEquals(target, admin))
        {
            AdminCommands.Message(admin, "You cannot go to yourself.");
            return false;
        }

        try
        {
            admin.TeleportTo(target.X, target.Y, target.Z, target.InstanceId, target.Heading);
            AdminCommands.Message(admin, $"You are teleported to {target.Name}.");
        }
        catch (ArgumentOutOfRangeException)
        {
            AdminCommands.Message(admin, "That destination is outside the map.");
            return false;
        }

        return ShowPage(admin);
    }

    /// <summary>Kills the administrator's target, as the page's button does.</summary>
    private bool Kill(Player admin)
    {
        if (admin.Target is not Creature target)
        {
            AdminCommands.Message(admin, "Invalid target.");
            return false;
        }

        if (target.IsDead)
        {
            AdminCommands.Message(admin, $"{target.Name} is already dead.");
            return false;
        }

        target.Die(admin);
        AdminCommands.Message(admin, $"You killed {target.Name}.");
        return ShowPage(admin);
    }

    /// <summary>Disconnects a named character. A character no client drives has nothing to disconnect.</summary>
    private bool Kick(Player admin, string[] arguments)
    {
        if (arguments.Length == 0 || world.FindPlayer(arguments[0]) is not { } target)
        {
            AdminCommands.Message(admin, "That character is not in the world.");
            return false;
        }

        target.Notifier?.Disconnect();
        AdminCommands.Message(admin, $"You kicked {target.Name} from the game.");
        return ShowPage(admin);
    }

    private bool Recall(Player admin, string name)
    {
        if (world.FindPlayer(name) is not { } target)
        {
            return false;
        }

        try
        {
            target.TeleportTo(admin.X, admin.Y, admin.Z, admin.InstanceId, admin.Heading);
            AdminCommands.Message(target, "An administrator recalled you.");
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }
}
