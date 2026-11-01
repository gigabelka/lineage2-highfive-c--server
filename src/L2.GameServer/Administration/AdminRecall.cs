#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminTeleport.java (the admin_recall branch: the named character is moved
// to the administrator) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//recall name</c> moves a character to the administrator's point and instance. The reference also accepts an offline character and changes its stored
/// position; the port refuses one, because it has no stored position to change.
/// </summary>
public sealed class AdminRecall(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_recall"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0)
        {
            AdminCommands.Message(player, "Usage: //recall <character name>");
            return false;
        }

        var target = AdminCommands.FindPlayer(world, string.Join(' ', arguments));
        if (target is null)
        {
            AdminCommands.Message(player, "That character is not in the world.");
            return false;
        }

        try
        {
            target.TeleportTo(player.X, player.Y, player.Z, player.InstanceId, player.Heading);
            AdminCommands.Message(player, $"{target.Name} was recalled.");
            if (!ReferenceEquals(target, player))
            {
                AdminCommands.Message(target, "An administrator recalled you.");
            }

            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            AdminCommands.Message(player, "The administrator's point is outside the map.");
            return false;
        }
    }
}
