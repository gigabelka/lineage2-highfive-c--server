#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminSpawn.java (admin_spawn, admin_spawn_monster and admin_spawn_once:
// the template by id or by name, the count, and the permanent flag the sandbox does not have) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Handlers;
using L2.GameServer.Sandbox;

namespace L2.GameServer.Administration;

/// <summary>
/// Spawns NPCs on demand at the administrator's point: <c>//spawn &lt;id or name&gt; [count]</c>, <c>//spawn_monster</c> and <c>//spawn_once</c>. The sandbox has
/// no spawn data and no respawn task, so the reference's third command is the same as the second: every monster remains until it dies or is unspawned. When
/// <c>Sandbox.ini</c> names a roster, only the templates of the roster may be spawned.
/// </summary>
public sealed class AdminSpawn(SandboxSpawner spawner, NpcTemplates templates, SandboxConfig sandbox) : IAdminCommandHandler
{
    /// <summary>The largest number of NPCs one command spawns, so that a mistyped number cannot flood the world.</summary>
    private const int MaximumCount = 100;

    private static readonly string[] CommandNames = ["admin_spawn", "admin_spawn_monster", "admin_spawn_once"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0)
        {
            AdminCommands.Message(player, "Usage: //spawn <npc id or name> [count]");
            return false;
        }

        if (!TryFindTemplate(arguments, out var template, out var remaining) || template is null)
        {
            AdminCommands.Message(player, "There is no NPC template with that id or name.");
            return false;
        }

        var count = 1;
        if (remaining.Length > 0 && !int.TryParse(remaining[0], out count))
        {
            AdminCommands.Message(player, "Specify a valid count.");
            return false;
        }

        if (count < 1 || count > MaximumCount)
        {
            AdminCommands.Message(player, $"The count must be between 1 and {MaximumCount}.");
            return false;
        }

        if (sandbox.Roster.Count > 0 && !sandbox.Roster.Contains(template.Id))
        {
            AdminCommands.Message(
                player,
                $"{template.Name} ({template.Id}) is not in Sandbox.ini's SpawnRoster: {string.Join(", ", sandbox.Roster)}.");
            return false;
        }

        var spawned = 0;
        for (var index = 0; index < count; index++)
        {
            var x = player.X + (((index % 5) - 2) * 40);
            var y = player.Y + ((index / 5) * 40);
            try
            {
                spawner.Spawn(template.Id, x, y, player.Z, player.InstanceId, player.Heading);
                spawned++;
            }
            catch (NotSupportedException exception)
            {
                AdminCommands.Message(player, exception.Message);
                break;
            }
            catch (ArgumentException exception)
            {
                AdminCommands.Message(player, exception.Message);
                break;
            }
        }

        if (spawned > 0)
        {
            AdminCommands.Message(player, $"Spawned {spawned} x {template.Name} ({template.Id}).");
        }

        return spawned > 0;
    }

    /// <summary>
    /// Finds the template: a whole number is an id, and otherwise the longest prefix of the arguments that names a template is its name. The arguments after
    /// the name are the count.
    /// </summary>
    private bool TryFindTemplate(string[] arguments, out NpcTemplate? template, out string[] remaining)
    {
        if (int.TryParse(arguments[0], out var id))
        {
            template = templates.Find(id);
            remaining = arguments[1..];
            return template is not null;
        }

        for (var take = arguments.Length; take >= 1; take--)
        {
            var name = string.Join(' ', arguments[..take]).Replace('_', ' ');
            template = templates.All.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
            if (template is not null)
            {
                remaining = arguments[take..];
                return true;
            }
        }

        template = null;
        remaining = [];
        return false;
    }
}
