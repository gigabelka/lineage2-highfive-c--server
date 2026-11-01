#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminShutdown.java (admin_server_shutdown, admin_server_restart and
// admin_server_abort) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Administration;

/// <summary>
/// Schedules a stop of the host after a number of seconds, or cancels one: <c>//server_shutdown &lt;seconds&gt;</c>, <c>//server_restart &lt;seconds&gt;</c>
/// and <c>//server_abort</c>. The restart stops the process; the operator or the service manager launches it again.
/// </summary>
public sealed class AdminShutdown(GameShutdown shutdown, ILogger<AdminShutdown> logger) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_server_shutdown", "admin_server_restart", "admin_server_abort"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        if (string.Equals(token, "admin_server_abort", StringComparison.OrdinalIgnoreCase))
        {
            AdminCommands.Message(player, shutdown.Abort());
            return true;
        }

        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var seconds) || seconds < 0)
        {
            AdminCommands.Message(player, $"Usage: //{AdminCommands.WithoutPrefix(token)} <seconds>");
            return false;
        }

        var restart = string.Equals(token, "admin_server_restart", StringComparison.OrdinalIgnoreCase);
        AdminCommands.Message(player, shutdown.Schedule(seconds, restart));
        logger.LogInformation(
            "{Character} ({ObjectId}) scheduled a server {Action} in {Seconds} seconds.",
            player.Name,
            player.ObjectId,
            restart ? "restart" : "shutdown",
            seconds);
        return true;
    }
}
