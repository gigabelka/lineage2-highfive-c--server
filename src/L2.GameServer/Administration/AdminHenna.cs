#nullable enable
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//henna</c> opens the window of the hennas the character may draw. The reference opens it from a symbol maker NPC, and the sandbox has no service NPC,
/// so the administrative command is the sandbox's way to the window; the client's own packets of the window then work as the reference's do.
/// </summary>
public sealed class AdminHenna(GameData data) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_henna"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        player.Notifier?.SendHennaEquipList(data.Registries.Hennas.AllowedFor(player.ClassId));
        if (player.EmptyHennaSlots == 0)
        {
            AdminCommands.Message(player, "The character has no henna slot; a base class has none until its first profession.");
        }

        return true;
    }
}
