#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminHeal.java (the target, a character by name, and the radius) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//heal</c> restores the HP, MP and, for a character, the CP of its target, of a character by name, or of every creature within a radius. A dead creature
/// keeps its death; the command does not resurrect it.
/// </summary>
public sealed class AdminHeal(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_heal"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0)
        {
            Heal(player, AdminCommands.TargetOrSelf(player) as Creature ?? player);
            return true;
        }

        if (AdminCommands.FindPlayer(world, arguments[0]) is { } named)
        {
            Heal(player, named);
            return true;
        }

        if (AdminCommands.TryParseRadius(arguments[0], out var radius))
        {
            var healed = WorldRegistry.GetVisibleObjectsInRange<Creature>(player, radius)
                .Where(creature => !ReferenceEquals(creature, player))
                .ToList();
            foreach (var creature in healed)
            {
                Restore(creature);
            }

            AdminCommands.Message(player, $"Healed {healed.Count} creature(s) within {radius} units.");
            return true;
        }

        AdminCommands.Message(player, "Incorrect target or radius.");
        return false;
    }

    private static void Heal(Player admin, Creature target)
    {
        Restore(target);
        AdminCommands.Message(admin, $"{target.Name} was healed.");
    }

    private static void Restore(Creature creature)
    {
        creature.CurrentHp = creature.MaxHp;
        creature.CurrentMp = creature.MaxMp;
        if (creature is Player player)
        {
            player.CurrentCp = player.MaxCp;
            player.Notifier?.SendUserInfo();
        }
    }
}
