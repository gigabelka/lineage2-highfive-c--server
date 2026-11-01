#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminCreateItem.java (admin_itemcreate and admin_create_item: the template,
// the count, the refusal of more than ten of a non-stackable item, and the enchant of the new item) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// Creates items in the administrator's inventory: <c>//create_item &lt;item id&gt; [count] [enchant]</c>, and <c>//itemcreate</c> for the reference's item
/// creation page. More than ten of a non-stackable item is refused, as the reference refuses it.
/// </summary>
public sealed class AdminCreateItem(GameData data, AdminHtml html) : IAdminCommandHandler
{
    /// <summary>The most of a non-stackable item one command creates, as the reference's limit.</summary>
    private const int MaximumNonStackable = 10;

    private static readonly string[] CommandNames = ["admin_itemcreate", "admin_create_item"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        if (string.Equals(token, "admin_itemcreate", StringComparison.OrdinalIgnoreCase))
        {
            html.Show(player, "itemcreation.htm");
            return true;
        }

        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var itemId))
        {
            AdminCommands.Message(player, "Usage: //create_item <item id> [count] [enchant]");
            return false;
        }

        var count = 1L;
        if (arguments.Length > 1 && !long.TryParse(arguments[1], out count))
        {
            AdminCommands.Message(player, "Specify a valid count.");
            return false;
        }

        var enchant = 0;
        if (arguments.Length > 2 && !int.TryParse(arguments[2], out enchant))
        {
            AdminCommands.Message(player, "Specify a valid enchant level.");
            return false;
        }

        if (count < 1)
        {
            AdminCommands.Message(player, "The count must be at least one.");
            return false;
        }

        var template = data.Items.Find(itemId);
        if (template is null)
        {
            AdminCommands.Message(player, $"The item {itemId} does not exist.");
            return false;
        }

        if (!template.Stackable && count > MaximumNonStackable)
        {
            AdminCommands.Message(player, $"{template.Name} does not stack; at most {MaximumNonStackable} can be created at once.");
            return false;
        }

        var item = player.Inventory.AddItem(template, count);
        if (enchant > 0 && template.EnchantEnabled)
        {
            item.EnchantLevel = enchant;
        }
        else if (enchant > 0)
        {
            AdminCommands.Message(player, $"{template.Name} is not enchantable; the enchant level was not applied.");
        }

        player.Notifier?.SendItems();
        AdminCommands.Message(player, $"Created {count} x {template.Name} ({template.Id}).");
        return true;
    }
}
