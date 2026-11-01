#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminDestroyItems.java (admin_destroy_items and the three aliases: the
// worn items are kept unless the command names them) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//destroy_items</c> removes every item the administrator carries but does not wear; <c>//destroy_all_items</c>, and the aliases without the underscore,
/// remove the worn items too. The command acts on the administrator's own inventory, as the reference's does.
/// </summary>
public sealed class AdminDestroyItems : IAdminCommandHandler
{
    private static readonly string[] CommandNames =
    [
        "admin_destroy_items",
        "admin_destroy_all_items",
        "admin_destroyitems",
        "admin_destroyallitems",
    ];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, _) = AdminCommands.Split(command);
        var includingEquipped = token.Contains("all", StringComparison.OrdinalIgnoreCase);

        var destroyed = 0;
        foreach (var item in player.Inventory.Items.ToList())
        {
            if (item.IsEquipped && !includingEquipped)
            {
                continue;
            }

            player.Inventory.DestroyItem(item, item.Count);
            destroyed++;
        }

        player.Notifier?.SendItems();
        AdminCommands.Message(
            player,
            destroyed == 0
                ? "There was nothing to destroy."
                : $"Destroyed {destroyed} item stack(s){(includingEquipped ? ", the worn ones included" : ", the worn ones kept")}.");
        return true;
    }
}
