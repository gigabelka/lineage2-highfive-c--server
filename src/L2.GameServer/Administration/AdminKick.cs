#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminKick.java and AdminDisconnect.java (the named kick, the kick of every
// character that is not a game master, and the disconnect of the targeted character) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// Kicks characters out of the game: <c>//kick name</c> disconnects one by name, <c>//kick_non_gm</c> disconnects every character whose access level is not a
/// game master's, and <c>//character_disconnect</c> disconnects the administrator's target. The disconnect saves the character, as the client's own does.
/// </summary>
/// <remarks>
/// The reference closes the client through <c>Disconnection.storeAndDeleteWith</c> and sends it <c>LeaveWorld</c>. The port asks the character's notifier to
/// close the connection, which runs the same save and leaves the client at the login screen. A character no client drives, such as a bridge agent, has no
/// notifier and cannot be kicked; the command says so.
/// </remarks>
public sealed class AdminKick(WorldRegistry world, AdminData data) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_kick", "admin_kick_non_gm", "admin_character_disconnect"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        return token.ToLowerInvariant() switch
        {
            "admin_kick" => KickNamed(player, arguments),
            "admin_kick_non_gm" => KickNonGm(player),
            "admin_character_disconnect" => DisconnectTarget(player),
            _ => false,
        };
    }

    private bool KickNamed(Player admin, string[] arguments)
    {
        if (arguments.Length == 0)
        {
            AdminCommands.Message(admin, "Usage: //kick <character name>");
            return false;
        }

        if (world.FindPlayer(arguments[0]) is not { } target)
        {
            AdminCommands.Message(admin, $"{arguments[0]} is not in the game.");
            return false;
        }

        if (target.Notifier is null)
        {
            AdminCommands.Message(admin, $"{target.Name} has no client to disconnect.");
            return false;
        }

        target.Notifier.Disconnect();
        AdminCommands.Message(admin, $"You kicked {target.Name} from the game.");
        return true;
    }

    private bool KickNonGm(Player admin)
    {
        var kicked = 0;
        foreach (var character in world.Players.ToList())
        {
            if (ReferenceEquals(character, admin) || character.Notifier is null || data.GetAccessLevel(character.AccessLevel).IsGm)
            {
                continue;
            }

            character.Notifier.Disconnect();
            kicked++;
        }

        AdminCommands.Message(admin, $"Kicked {kicked} player(s).");
        return true;
    }

    private static bool DisconnectTarget(Player admin)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "That is an incorrect target.");
            return false;
        }

        if (ReferenceEquals(target, admin))
        {
            AdminCommands.Message(admin, "You cannot disconnect your own character.");
            return false;
        }

        if (target.Notifier is null)
        {
            AdminCommands.Message(admin, $"{target.Name} has no client to disconnect.");
            return false;
        }

        target.Notifier.Disconnect();
        AdminCommands.Message(admin, $"{target.Name} was disconnected from the server.");
        return true;
    }
}
