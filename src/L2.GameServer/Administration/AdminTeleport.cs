#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminTeleport.java (admin_move_to and admin_teleportto) (MIT, Copyright
// (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//move_to x y z</c> moves the administrator to a point, and <c>//teleportto name</c> moves it to a character. The move is instant and the character ends
/// its attack, cast and walk, as the reference's <c>teleToLocation</c> does.
/// </summary>
public sealed class AdminTeleport(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_move_to", "admin_teleportto"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        return string.Equals(token, "admin_move_to", StringComparison.OrdinalIgnoreCase)
            ? MoveTo(player, arguments)
            : TeleportToCharacter(player, arguments);
    }

    private static bool MoveTo(Player admin, string[] arguments)
    {
        if (!AdminCommands.TryParseCoordinates(arguments, out var x, out var y, out var z))
        {
            AdminCommands.Message(admin, "Usage: //move_to <x> <y> <z>");
            return false;
        }

        return Teleport(admin, x, y, z, admin.InstanceId, "the point");
    }

    private bool TeleportToCharacter(Player admin, string[] arguments)
    {
        if (arguments.Length == 0)
        {
            AdminCommands.Message(admin, "Usage: //teleportto <character name>");
            return false;
        }

        var target = AdminCommands.FindPlayer(world, string.Join(' ', arguments));
        if (target is null)
        {
            AdminCommands.Message(admin, "That character is not in the world.");
            return false;
        }

        return Teleport(admin, target.X, target.Y, target.Z, target.InstanceId, target.Name);
    }

    private static bool Teleport(Player admin, int x, int y, int z, int instanceId, string place)
    {
        try
        {
            admin.TeleportTo(x, y, z, instanceId);
            AdminCommands.Message(admin, $"You have been teleported to {place}.");
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            AdminCommands.Message(admin, "That destination is outside the map.");
            return false;
        }
    }
}
