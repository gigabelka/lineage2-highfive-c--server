#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminReload.java (the command and its list of the reference's reloadable
// components) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//reload admin</c> reads <c>AccessLevels.xml</c> and <c>AdminCommands.xml</c> again; <c>//reload html</c> does nothing, because the port reads every page
/// from disk. The datapack tables (items, skills, NPCs) are loaded once into objects the world holds, and reloading them is not ported; the handler tells the
/// administrator which types it can reload and refuses the rest.
/// </summary>
public sealed class AdminReload(AdminData data, ILogger<AdminReload> logger) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_reload"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0)
        {
            AdminCommands.Message(player, "Usage: //reload admin|html. The datapack tables cannot be reloaded by this build.");
            return false;
        }

        switch (arguments[0].ToLowerInvariant())
        {
            case "admin":
            case "access":
                return ReloadAdminData(player);
            case "html":
            case "htm":
                AdminCommands.Message(player, "HTML pages are read from disk on every request; there is nothing to reload.");
                return true;
            case "config":
                AdminCommands.Message(player, "The configuration is read at start-up and is not reloaded by this build.");
                return false;
            default:
                AdminCommands.Message(player, $"'{arguments[0]}' cannot be reloaded by this build. Use admin or html.");
                return false;
        }
    }

    private bool ReloadAdminData(Player player)
    {
        try
        {
            data.Reload();
            AdminCommands.Message(player, $"Reloaded {data.Levels.Count} access levels and {data.Rights.Count} access commands.");
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The access data could not be reloaded; the old data stays in place.");
            AdminCommands.Message(player, $"The access data could not be reloaded: {exception.Message}");
            return false;
        }
    }
}
