#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminSummon.java (the two ranges of the id: an item below one million, an
// NPC above it, which is spawned once). The reference file is GPL; only its behaviour and command names are taken, not its code. See PLAN.md, Licensing.
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//summon &lt;id&gt; [count]</c> creates items or NPCs by one command: an id below 1000000 is an item, and an id of 1000000 or more is an NPC template
/// whose id is the rest. The work is done by the item and the spawn commands, so the access checks, the sandbox roster and the messages stay the same.
/// </summary>
public sealed class AdminSummon(AdminCreateItem createItem, AdminSpawn spawn) : IAdminCommandHandler
{
    /// <summary>The first id that names an NPC rather than an item.</summary>
    private const int NpcIdOffset = 1_000_000;

    private static readonly string[] CommandNames = ["admin_summon"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var id))
        {
            AdminCommands.Message(player, "Usage: //summon <id> [count]");
            return false;
        }

        var count = 1L;
        if (arguments.Length > 1 && !long.TryParse(arguments[1], out count))
        {
            AdminCommands.Message(player, "Incorrect format for the command 'summon'.");
            return false;
        }

        if (id <= 0 || count <= 0)
        {
            AdminCommands.Message(player, "Usage: //summon <id> [count]");
            return false;
        }

        if (id >= NpcIdOffset)
        {
            id -= NpcIdOffset;
            AdminCommands.Message(player, "This is a temporary spawn; the NPC will not respawn.");
            return spawn.OnCommand($"admin_spawn_once {id} {count}", player);
        }

        return createItem.OnCommand($"admin_create_item {id} {count}", player);
    }
}
