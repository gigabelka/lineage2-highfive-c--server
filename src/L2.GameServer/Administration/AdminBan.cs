#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminPunishment.java (the ban and the unban of a character) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//ban_char [name]</c> bans a character by setting its access level to the banned level, -1, and disconnecting it; <c>//unban_char [name]</c> puts the level
/// back to 0. Without a name the administrator's target is used.
/// </summary>
/// <remarks>
/// The reference's punishment table keeps a reason, an expiry and separate bans of the account, the hardware id and the chat. The port has no punishment table;
/// the banned access level, which refuses the character at the login and closes a selected one, is the part it has. The other punishment commands and their pages
/// are not served; the difference is recorded in <c>docs/administration.md</c>.
/// </remarks>
public sealed class AdminBan(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_ban_char", "admin_unban_char"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        var target = arguments.Length > 0 ? world.FindPlayer(arguments[0]) : player.Target as Player;
        if (target is null)
        {
            AdminCommands.Message(player, "You must target a character, or name an online one.");
            return false;
        }

        if (string.Equals(token, "admin_ban_char", StringComparison.OrdinalIgnoreCase))
        {
            target.AccessLevel = -1;
            target.Notifier?.Disconnect();
            AdminCommands.Message(player, $"{target.Name} is banned.");
            return true;
        }

        target.AccessLevel = 0;
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(player, $"{target.Name} is unbanned.");
        AdminCommands.Message(target, "An administrator unbanned you.");
        return true;
    }
}
