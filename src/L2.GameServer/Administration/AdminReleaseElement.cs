#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/bypass/npc/ReleaseAttribute.java (the window of the items whose elemental attribute may be
// released) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//releaseattribute</c> opens the window of the items whose elemental attribute the character may release, with the price of each. The reference opens
/// it from a merchant's <c>ReleaseAttribute</c> bypass, and the sandbox has no such NPC, so the administrative command is the sandbox's way to the window;
/// the client's own release request then works as the reference's does.
/// </summary>
public sealed class AdminReleaseElement : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_releaseattribute"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var items = player.Inventory.Items.Where(item => item.Elementals.Count > 0).ToList();
        player.Notifier?.SendAttributeReleaseWindow(items);
        if (items.Count == 0)
        {
            AdminCommands.Message(player, "The character wears and carries no item whose attribute could be released.");
        }

        return true;
    }
}
