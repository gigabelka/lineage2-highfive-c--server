#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminAnnouncements.java (the three immediate announcements: normal,
// critical and on-screen) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// Sends a line to every character online: <c>//announce</c> and <c>//announce_crit</c> as an announcement, and <c>//announce_screen</c> as a line in the middle of
/// the screen. The port has no system-message or screen-message packet, so all three reach the character through its notifier, which shows a short page; the
/// difference is recorded in <c>docs/administration.md</c>.
/// </summary>
/// <remarks>
/// The reference's <c>//announces</c> manages the announcements stored in the database, with delays and repetitions. That table and its scheduler are not ported;
/// the immediate announcements are.
/// </remarks>
public sealed class AdminAnnounce(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_announce", "admin_announce_crit", "admin_announce_screen"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0)
        {
            AdminCommands.Message(player, "Syntax: //announce <text>");
            return false;
        }

        var text = string.Join(' ', arguments);
        if (string.Equals(token, "admin_announce_crit", StringComparison.OrdinalIgnoreCase))
        {
            text = $"[Critical] {text}";
        }
        else if (string.Equals(token, "admin_announce_screen", StringComparison.OrdinalIgnoreCase))
        {
            text = $"[Screen] {text}";
        }

        var heard = 0;
        foreach (var character in world.Players.ToList())
        {
            if (character.Notifier is null)
            {
                continue;
            }

            character.Notifier.SendMessage(text);
            heard++;
        }

        AdminCommands.Message(player, $"Announced to {heard} character(s).");
        return true;
    }
}
