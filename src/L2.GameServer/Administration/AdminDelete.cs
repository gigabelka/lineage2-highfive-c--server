#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminDelete.java (the deletion of the targeted NPC, or of every NPC within
// a radius) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//delete [radius]</c> removes the NPC the administrator targets, or every NPC within the radius, from the world. The sandbox has no spawn data and no
/// respawn task, so a deleted NPC stays gone; <c>//spawn</c> puts a new one there.
/// </summary>
/// <remarks>
/// The reference also deletes the spawn an NPC came from and its raid-boss entry, and has a territory-group variant. The port's NPCs are placed by the sandbox and
/// have no spawn record or territory, so only the object is removed.
/// </remarks>
public sealed class AdminDelete : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_delete"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        if (arguments.Length > 0 && AdminCommands.TryParseRadius(arguments[0], out var radius) && radius > 0)
        {
            var npcs = WorldRegistry.GetVisibleObjectsInRange<Npc>(player, radius).ToList();
            foreach (var npc in npcs)
            {
                npc.DecayMe();
            }

            AdminCommands.Message(player, $"Deleted {npcs.Count} NPC(s) within {radius} units.");
            return true;
        }

        if (player.Target is not Npc target)
        {
            AdminCommands.Message(player, "Incorrect target: select an NPC, or give a radius.");
            return false;
        }

        target.DecayMe();
        AdminCommands.Message(player, $"Deleted {target.Name} from object id {target.ObjectId}.");
        return true;
    }
}
