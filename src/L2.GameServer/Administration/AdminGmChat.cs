#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminGmChat.java (the GM chat and its menu) (MIT, Copyright (c) 2013
// L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//gmchat text</c> sends a line to every game master online, and <c>//gmchat_menu</c> opens the GM menu. The line carries the sender's name, as the
/// reference's alliance-chat packet does.
/// </summary>
/// <remarks>
/// The reference broadcasts a <c>CreatureSay</c> of the alliance channel. The port has no chat packet, so the line reaches each game master as a short page, the
/// same way every other command answer does; the difference is recorded in <c>docs/administration.md</c>.
/// </remarks>
public sealed class AdminGmChat(WorldRegistry world, AdminData data, AdminHtml html) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_gmchat", "admin_gmchat_menu"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        if (string.Equals(token, "admin_gmchat_menu", StringComparison.OrdinalIgnoreCase))
        {
            html.Show(player, "gm_menu.htm");
            return true;
        }

        if (arguments.Length == 0)
        {
            AdminCommands.Message(player, "Usage: //gmchat <text>");
            return false;
        }

        var line = $"[GM] {player.Name}: {string.Join(' ', arguments)}";
        var heard = 0;
        foreach (var character in world.Players.ToList())
        {
            if (!data.GetAccessLevel(character.AccessLevel).IsGm || character.Notifier is null)
            {
                continue;
            }

            character.Notifier.SendMessage(line);
            heard++;
        }

        return heard > 0;
    }
}
