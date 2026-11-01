#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminInvul.java (the toggle of the administrator and of its target)
// (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// Toggles the administrative invulnerability: <c>//invul</c> on the administrator, <c>//setinvul</c> on its target, which must be a character.
/// </summary>
public sealed class AdminInvul : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_invul", "admin_setinvul"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, _) = AdminCommands.Split(command);
        if (string.Equals(token, "admin_invul", StringComparison.OrdinalIgnoreCase))
        {
            Toggle(player, player);
            return true;
        }

        if (player.Target is not Player target)
        {
            AdminCommands.Message(player, "You must target a character.");
            return false;
        }

        Toggle(target, player);
        return true;
    }

    private static void Toggle(Player target, Player admin)
    {
        target.IsInvulnerable = !target.IsInvulnerable;
        var state = target.IsInvulnerable ? "invulnerable" : "mortal";
        AdminCommands.Message(target, $"You are now {state}.");
        if (!ReferenceEquals(target, admin))
        {
            AdminCommands.Message(admin, $"You made {target.Name} {state}.");
        }
    }
}
