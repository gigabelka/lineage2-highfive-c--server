#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminGm.java (the removal of the administrator's own GM status) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//gm</c> removes the administrator's own GM status by setting its access level to 0, which is the level of an ordinary player. The new level is written
/// with the character when it leaves the world.
/// </summary>
public sealed class AdminGm(AdminData data, ILogger<AdminGm> logger) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_gm"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        if (!data.GetAccessLevel(player.AccessLevel).IsGm)
        {
            AdminCommands.Message(player, "You are not a game master.");
            return false;
        }

        player.AccessLevel = 0;
        AdminCommands.Message(player, "You no longer have GM status.");
        logger.LogInformation(
            "GM {Character} ({ObjectId}) turned its GM status off.",
            player.Name,
            player.ObjectId);
        return true;
    }
}
