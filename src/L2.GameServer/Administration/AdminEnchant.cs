#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminEnchant.java (the per-slot commands and the enchant menu) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// Sets the enchant level of the item the targeted character wears in one paperdoll slot: <c>//seteh</c> the helmet, <c>//setec</c> the chest, <c>//setel</c>
/// the legs, <c>//setew</c> the right hand and so on. <c>//enchant</c> opens the reference's enchant page.
/// </summary>
/// <remarks>
/// The reference's comments number the slots as an older client did and its commands pass those numbers to the paperdoll: <c>seteh 6</c> would change the chest
/// in this tree, whose slot 6 is the chest. The port binds each command to the slot its name means instead. The enchant functions of M9b read the item's
/// current level, so the statistics change with the level; the skill an item gives from +4 is taken away or given here as it is on an enchant.
/// </remarks>
public sealed class AdminEnchant(AdminHtml html) : IAdminCommandHandler
{
    private readonly record struct SlotCommand(int Slot, string Label);

    private static readonly Dictionary<string, SlotCommand> Slots = new(StringComparer.OrdinalIgnoreCase)
    {
        ["admin_seteh"] = new(Paperdoll.Head, "helmet"),
        ["admin_setec"] = new(Paperdoll.Chest, "chest"),
        ["admin_seteg"] = new(Paperdoll.Gloves, "gloves"),
        ["admin_setel"] = new(Paperdoll.Legs, "legs"),
        ["admin_seteb"] = new(Paperdoll.Feet, "boots"),
        ["admin_setew"] = new(Paperdoll.RightHand, "right hand"),
        ["admin_setes"] = new(Paperdoll.LeftHand, "left hand"),
        ["admin_setle"] = new(Paperdoll.Lear, "left ear"),
        ["admin_setre"] = new(Paperdoll.Rear, "right ear"),
        ["admin_setlf"] = new(Paperdoll.Lfinger, "left finger"),
        ["admin_setrf"] = new(Paperdoll.Rfinger, "right finger"),
        ["admin_seten"] = new(Paperdoll.Neck, "neck"),
        ["admin_setun"] = new(Paperdoll.Under, "underwear"),
        ["admin_setba"] = new(Paperdoll.Cloak, "cloak"),
        ["admin_setbe"] = new(Paperdoll.Belt, "belt"),
    };

    private static readonly string[] CommandNames = [.. Slots.Keys, "admin_enchant"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        if (string.Equals(token, "admin_enchant", StringComparison.OrdinalIgnoreCase))
        {
            html.Show(player, "enchant.htm");
            return true;
        }

        if (!Slots.TryGetValue(token, out var slot))
        {
            return false;
        }

        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var level))
        {
            AdminCommands.Message(player, "Please specify a valid new enchant value.");
            return false;
        }

        if (level is < 0 or > 65535)
        {
            AdminCommands.Message(player, "The enchant level must be between 0 and 65535.");
            return false;
        }

        var target = player.Target as Player ?? player;
        var item = target.Inventory.ItemInSlot(slot.Slot);
        if (item is null)
        {
            AdminCommands.Message(player, $"{target.Name} wears nothing in the {slot.Label} slot.");
            return false;
        }

        var previous = item.EnchantLevel;
        item.EnchantLevel = level;
        target.RefreshEnchant4Skill(item);
        target.Notifier?.SendItems();
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(player, $"Changed the enchant of {target.Name}'s {item.Template.Name} from {previous} to {level}.");
        if (!ReferenceEquals(target, player))
        {
            AdminCommands.Message(target, $"An administrator changed the enchant of your {item.Template.Name} from {previous} to {level}.");
        }

        return true;
    }
}
