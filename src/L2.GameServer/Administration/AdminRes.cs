#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminRes.java (the target, a character by name, the radius, and the
// monster-only variant) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//res</c> resurrects a dead character (or the creature of the administrator's target), and <c>//res_monster</c> a dead monster. A character is revived
/// with all three vitals and told with the revive packet; a monster simply returns to life.
/// </summary>
public sealed class AdminRes(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_res", "admin_res_monster"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        var monstersOnly = string.Equals(token, "admin_res_monster", StringComparison.OrdinalIgnoreCase);

        if (arguments.Length == 0)
        {
            var target = player.Target as Creature ?? (monstersOnly ? null : player);
            if (target is null)
            {
                AdminCommands.Message(player, "You must target a monster.");
                return false;
            }

            return Resurrect(player, target, monstersOnly);
        }

        if (!monstersOnly && AdminCommands.FindPlayer(world, arguments[0]) is { } named)
        {
            return Resurrect(player, named, monstersOnly);
        }

        if (AdminCommands.TryParseRadius(arguments[0], out var radius))
        {
            var dead = WorldRegistry.GetVisibleObjectsInRange<Creature>(player, radius)
                .Where(creature => !ReferenceEquals(creature, player))
                .Where(creature => monstersOnly ? creature is not Player : creature is Player)
                .Where(creature => creature.IsDead)
                .ToList();
            foreach (var creature in dead)
            {
                Revive(creature);
            }

            AdminCommands.Message(player, $"Resurrected {dead.Count} creature(s) within {radius} units.");
            return true;
        }

        AdminCommands.Message(player, "Enter a valid character name or radius.");
        return false;
    }

    private static bool Resurrect(Player admin, Creature target, bool monstersOnly)
    {
        if (monstersOnly && target is Player)
        {
            AdminCommands.Message(admin, "You must target a monster.");
            return false;
        }

        if (!target.IsDead)
        {
            AdminCommands.Message(admin, $"{target.Name} is not dead.");
            return false;
        }

        Revive(target);
        AdminCommands.Message(admin, $"{target.Name} was resurrected.");
        return true;
    }

    private static void Revive(Creature creature)
    {
        creature.Revive(1.0, 1.0, 1.0);
        if (creature is Player player)
        {
            player.Notifier?.SendRevive();
        }
    }
}
