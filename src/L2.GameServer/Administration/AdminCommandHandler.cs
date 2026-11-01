#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/handler/AdminCommandHandler.java (the lookup of the command, the GM check, the access check,
// the confirmation and the handler call) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Administration;

/// <summary>
/// Runs an administrative command for a character: it finds the handler by the command's first word, checks that the character is a game master and that its
/// access level reaches the command, and then calls the handler.
/// </summary>
/// <remarks>
/// The reference runs the handler on a pool thread, so that a slow command does not hold the packet thread, and sends a confirmation dialog for the
/// commands the file marks. The port runs the command on the packet thread: every command of M12a is fast, and a thread hop would put the handler's reply
/// out of order with the packet that asked for it. The confirmation dialog is not ported; a command that the file marks as confirmed runs at once, and the
/// difference is recorded in <c>docs/administration.md</c>.
/// </remarks>
public sealed class AdminCommandHandler(AdminData data, HandlerRegistries registries, ILogger<AdminCommandHandler> logger, GMAudit? audit = null)
{
    /// <summary>The access data the command rights come from.</summary>
    public AdminData Data => data;

    /// <summary>
    /// Runs a command such as <c>admin_spawn 20583 2</c> for a character. A command from a character that is not a game master is ignored without a
    /// message, as the reference ignores it.
    /// </summary>
    /// <returns>Whether a handler ran and accepted the command.</returns>
    public bool OnCommand(Player player, string fullCommand, bool useConfirm = true)
    {
        var level = data.GetAccessLevel(player.AccessLevel);
        if (!level.IsGm)
        {
            return false;
        }

        var text = fullCommand.Trim();
        if (text.Length == 0)
        {
            return false;
        }

        var space = text.IndexOf(' ');
        var command = space < 0 ? text : text[..space];
        if (!registries.Admin.TryGet(command, out var handler))
        {
            player.Notifier?.SendMessage($"The command '{WithoutPrefix(command)}' does not exist!");
            logger.LogWarning("No handler is registered for the admin command '{Command}'.", command);
            return false;
        }

        if (!data.HasAccess(command, level))
        {
            player.Notifier?.SendMessage("You do not have the access rights to use this command!");
            logger.LogWarning(
                "{Character} ({ObjectId}) tried the admin command '{Command}' without the access level it needs.",
                player.Name,
                player.ObjectId,
                command);
            return false;
        }

        if (useConfirm && data.RequireConfirm(command))
        {
            logger.LogDebug("The admin command '{Command}' asks for a confirmation, which the port does not show; it runs at once.", command);
        }

        try
        {
            var accepted = handler.OnCommand(text, player);
            if (accepted)
            {
                audit?.LogAction(player.Name, command, target: string.Empty, parameters: space < 0 ? string.Empty : text[(space + 1)..]);
            }

            return accepted;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            player.Notifier?.SendMessage($"The command '{WithoutPrefix(command)}' failed: {exception.Message}");
            logger.LogError(exception, "The admin command '{Command}' of {Character} failed.", command, player.Name);
            return false;
        }
    }

    private static string WithoutPrefix(string command) =>
        command.StartsWith("admin_", StringComparison.OrdinalIgnoreCase) ? command["admin_".Length..] : command;
}
