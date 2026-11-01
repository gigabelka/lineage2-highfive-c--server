#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/handler/VoicedCommandHandler.java and network/clientpackets/Say2.java (the routing of a text
// that starts with a dot to the handler of the command and the rest of the line as its parameters) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Administration;

/// <summary>
/// Runs a voiced command, which is a chat line that starts with a dot. The command is the first word after the dot, and everything after a space is its
/// parameters. The registries of M12a hold no voiced handler yet; the ClassMaster commands come with M12b.
/// </summary>
public sealed class VoicedCommandHandler(HandlerRegistries registries, ILogger<VoicedCommandHandler> logger)
{
    /// <summary>Runs the line for a character. A line that does not start with a dot, or names no handler, is ignored.</summary>
    /// <returns>Whether a handler ran and accepted the command.</returns>
    public bool OnCommand(Player player, string text)
    {
        var line = text.Trim();
        if (line.Length < 2 || line[0] != '.')
        {
            return false;
        }

        var body = line[1..];
        var space = body.IndexOf(' ');
        var command = space < 0 ? body : body[..space];
        var parameters = space < 0 ? string.Empty : body[(space + 1)..].Trim();
        if (!registries.Voiced.TryGet(command, out var handler))
        {
            return false;
        }

        try
        {
            return handler.OnCommand(command, player, parameters);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            player.Notifier?.SendMessage($"The command '{command}' failed: {exception.Message}");
            logger.LogError(exception, "The voiced command '{Command}' of {Character} failed.", command, player.Name);
            return false;
        }
    }
}
