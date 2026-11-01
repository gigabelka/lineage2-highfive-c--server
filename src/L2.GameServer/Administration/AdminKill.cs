#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminKill.java (the target, a character by name, and the radius around
// the administrator or that character) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//kill</c> kills the administrator's target, a character by name, or every creature within a radius of the administrator or of the named character;
/// <c>//kill_monster</c> refuses characters. A killed character's death reaches its client through the character's own death notice, as any other death does.
/// </summary>
public sealed class AdminKill(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_kill", "admin_kill_monster"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        var monstersOnly = string.Equals(token, "admin_kill_monster", StringComparison.OrdinalIgnoreCase);

        if (arguments.Length == 0)
        {
            if (player.Target is not Creature target || (monstersOnly && target is Player))
            {
                AdminCommands.Message(player, "Invalid target.");
                return false;
            }

            Kill(player, target);
            return true;
        }

        if (AdminCommands.FindPlayer(world, arguments[0]) is { } named)
        {
            if (arguments.Length > 1 && AdminCommands.TryParseRadius(arguments[1], out var radius))
            {
                KillAround(player, named, radius, monstersOnly);
                return true;
            }

            if (monstersOnly)
            {
                AdminCommands.Message(player, "You must target a monster.");
                return false;
            }

            Kill(player, named);
            return true;
        }

        if (AdminCommands.TryParseRadius(arguments[0], out var distance))
        {
            KillAround(player, player, distance, monstersOnly);
            return true;
        }

        AdminCommands.Message(player, "Usage: //kill <character name | radius>");
        return false;
    }

    private static void KillAround(Player admin, WorldObject origin, int radius, bool monstersOnly)
    {
        var victims = WorldRegistry.GetVisibleObjectsInRange<Creature>(origin, radius)
            .Where(creature => !ReferenceEquals(creature, admin) && (!monstersOnly || creature is not Player))
            .Where(creature => !creature.IsDead)
            .ToList();
        foreach (var victim in victims)
        {
            victim.Die(admin);
        }

        AdminCommands.Message(admin, $"Killed {victims.Count} creature(s) within {radius} units.");
    }

    private static void Kill(Player admin, Creature target)
    {
        if (target.IsDead)
        {
            AdminCommands.Message(admin, $"{target.Name} is already dead.");
            return;
        }

        target.Die(admin);
        AdminCommands.Message(admin, $"{target.Name} was killed.");
    }
}
