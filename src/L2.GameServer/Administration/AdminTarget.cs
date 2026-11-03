#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminTarget.java (the target of the administrator by a character's name)
// (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// Sets the target of the administrator by a character's name or object id: <c>//target Name</c>. The port has no target-selected packet, so the client
/// does not draw the target; the server-side target is what <c>//kill</c>, <c>//heal</c>, <c>//res</c> and the rest read.
/// </summary>
public sealed class AdminTarget(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_target"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0)
        {
            AdminCommands.Message(player, "Please specify a character's name.");
            return false;
        }

        var text = string.Join(' ', arguments);
        var target = int.TryParse(text, out var objectId) ? world.FindPlayer(objectId) : AdminCommands.FindPlayer(world, text);
        if (target is null)
        {
            AdminCommands.Message(player, $"The character {text} is not in the world.");
            return false;
        }

        player.SelectTarget(target);
        AdminCommands.Message(player, $"Target: {target.Name}.");
        return true;
    }
}
