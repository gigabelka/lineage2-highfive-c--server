#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminChangeAccessLevel.java (the level of the target, or of a named
// character, and the ban of a negative one) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//changelvl level</c> sets the access level of the administrator's target, and <c>//changelvl name level</c> of an online character by name. A negative
/// level bans the character and disconnects it; a level the access file does not declare is refused.
/// </summary>
/// <remarks>
/// The reference also changes the stored access level of a character that is offline. The port has no store at hand in the dispatcher, so an offline name is
/// refused; the level of an online character is written with the character when it leaves the world.
/// </remarks>
public sealed class AdminChangeAccessLevel(WorldRegistry world, AdminData data) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_changelvl"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        Player? target = null;
        int level;
        if (arguments.Length == 1 && int.TryParse(arguments[0], out level))
        {
            target = player.Target as Player;
        }
        else if (arguments.Length == 2 && int.TryParse(arguments[1], out level))
        {
            target = world.FindPlayer(arguments[0]);
            if (target is null)
            {
                AdminCommands.Message(player, "That character is not online; the port changes no stored level.");
                return false;
            }
        }
        else
        {
            AdminCommands.Message(player, "Usage: //changelvl <level>, or //changelvl <name> <level>");
            return false;
        }

        if (target is null)
        {
            AdminCommands.Message(player, "You must target a character, or name an online one.");
            return false;
        }

        if (level < 0)
        {
            target.AccessLevel = level;
            target.Notifier?.Disconnect();
            AdminCommands.Message(player, $"{target.Name} is banned and disconnected.");
            return true;
        }

        if (!data.HasAccessLevel(level))
        {
            AdminCommands.Message(player, $"There is no access level {level}; use one AccessLevels.xml declares.");
            return false;
        }

        var access = data.GetAccessLevel(level);
        target.AccessLevel = level;
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(player, $"{target.Name}'s access level is now {access.Name} ({level}).");
        AdminCommands.Message(target, $"Your access level was changed to {access.Name} ({level}).");
        return true;
    }
}
