#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{RequestHennaItemList,RequestHennaItemInfo,RequestHennaEquip,
// RequestHennaRemoveList,RequestHennaItemRemoveInfo,RequestHennaRemove}.java and entity/actor/Player.java (addHenna and removeHenna) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>
/// The hennas (the High Five symbols) from the client's side: the window that lists the hennas to draw, the information of one, the removal window,
/// and the two changes. The reference's packet handlers keep the checks and the inventory work; the port does the same here.
/// </summary>
public sealed partial class GameClient
{
    /// <summary>The line the reference sends when the character has no free henna slot.</summary>
    public const string NoHennaSlotMessage = "There is no slot to draw the symbol.";

    /// <summary>The line the reference sends when the dyes, the class or the Adena do not allow the henna.</summary>
    public const string CannotDrawHennaMessage = "The symbol cannot be drawn.";

    /// <summary>The line the reference sends after a henna is drawn.</summary>
    public const string HennaAddedMessage = "The symbol has been added.";

    /// <summary>The line the reference sends when the character cannot pay for the removal.</summary>
    public const string NotEnoughAdenaMessage = "You do not have enough Adena.";

    /// <summary>The line the reference sends after a henna is removed.</summary>
    public const string HennaDeletedMessage = "The symbol has been deleted.";

    /// <summary>Opens the window of the hennas the character may draw, with those its class may wear.</summary>
    internal void SendHennaEquipList()
    {
        if (Player is not { } player)
        {
            return;
        }

        player.Notifier?.SendHennaEquipList(Hennas.AllowedFor(player.ClassId));
    }

    /// <summary>Sends the information of one henna the character may draw. A dye the datapack does not hold is logged; the reference answers nothing.</summary>
    internal void SendHennaItemInfo(int dyeId)
    {
        if (Player is not { } player)
        {
            return;
        }

        if (Hennas.Find(dyeId) is not { } henna)
        {
            if (dyeId != 0)
            {
                _logger.LogWarning("The henna {DyeId} of {Character} is not in the datapack.", dyeId, player.Name);
            }

            return;
        }

        WritePacket(new HennaItemDrawInfoPacket(player, henna));
    }

    /// <summary>Opens the window of the hennas the character wears and may remove.</summary>
    internal void SendHennaRemoveList()
    {
        if (Player is { } player)
        {
            WritePacket(new HennaRemoveListPacket(player));
        }
    }

    /// <summary>Sends the information of removing one worn henna. A dye the character does not wear, or the datapack does not hold, is logged.</summary>
    internal void SendHennaItemRemoveInfo(int dyeId)
    {
        if (Player is not { } player || dyeId == 0)
        {
            return;
        }

        if (Hennas.Find(dyeId) is not { } henna)
        {
            _logger.LogWarning("The henna {DyeId} of {Character} is not in the datapack.", dyeId, player.Name);
            return;
        }

        WritePacket(new HennaItemRemoveInfoPacket(player, henna));
    }

    /// <summary>
    /// Draws a henna: the free slot, the class, the dyes and the Adena are checked, the dyes and the fee are spent, and the window and the character's info
    /// are sent again. The reference does the same in <c>Player.addHenna</c> and its packet.
    /// </summary>
    internal void EquipHenna(int dyeId)
    {
        if (Player is not { } player || !_flood.CanPerformTransaction())
        {
            return;
        }

        if (player.EmptyHennaSlots == 0)
        {
            player.Notifier?.SendMessage(NoHennaSlotMessage);
            return;
        }

        if (Hennas.Find(dyeId) is not { } henna)
        {
            _logger.LogWarning("The henna {DyeId} of {Character} is not in the datapack.", dyeId, player.Name);
            return;
        }

        var dyes = player.Inventory.GetItemCount(henna.DyeItemId);
        if (!henna.IsAllowedFor(player.ClassId) || dyes < henna.WearCount || player.Adena < henna.WearFee || !player.AddHenna(henna))
        {
            player.Notifier?.SendMessage(CannotDrawHennaMessage);
            return;
        }

        var changes = new List<ItemUpdate>(2);
        if (henna.WearCount > 0)
        {
            var stacks = player.Inventory.Items.Where(item => item.ItemId == henna.DyeItemId).ToList();
            player.Inventory.ConsumeItem(henna.DyeItemId, henna.WearCount);
            changes.AddRange(stacks.Select(stack => new ItemUpdate(stack, stack.Count > 0 ? ItemUpdateKind.Modified : ItemUpdateKind.Removed)));
        }

        SpendAdena(player, henna.WearFee, changes);
        WritePacket(new InventoryUpdatePacket(changes));
        WritePacket(new HennaInfoPacket(player));
        player.Notifier?.SendUserInfo();
        player.Notifier?.SendMessage(HennaAddedMessage);
    }

    /// <summary>
    /// Removes the henna of a dye the character wears: the fee is checked and spent, the dyes come back and the windows are sent again. The reference does the
    /// same in <c>Player.removeHenna</c> and its packet.
    /// </summary>
    internal void RemoveHenna(int dyeId)
    {
        if (Player is not { } player || !_flood.CanPerformTransaction())
        {
            return;
        }

        var slot = 0;
        for (var candidate = 1; candidate <= Player.HennaSlotCount; candidate++)
        {
            if (player.HennaInSlot(candidate)?.DyeId == dyeId)
            {
                slot = candidate;
                break;
            }
        }

        if (slot == 0 || player.HennaInSlot(slot) is not { } henna)
        {
            _logger.LogWarning("The character {Character} asked to remove the henna {DyeId}, which it does not wear.", player.Name, dyeId);
            return;
        }

        if (player.Adena < henna.CancelFee)
        {
            player.Notifier?.SendMessage(NotEnoughAdenaMessage);
            return;
        }

        player.RemoveHenna(slot);
        var changes = new List<ItemUpdate>(2);
        if (henna.CancelCount > 0 && _services.Data.Items.Find(henna.DyeItemId) is { } template)
        {
            var stacked = player.Inventory.FindByItemId(henna.DyeItemId) is not null;
            var stack = player.Inventory.AddItem(template, henna.CancelCount);
            changes.Add(new ItemUpdate(stack, stacked ? ItemUpdateKind.Modified : ItemUpdateKind.New));
        }

        SpendAdena(player, henna.CancelFee, changes);
        WritePacket(new InventoryUpdatePacket(changes));
        WritePacket(new HennaInfoPacket(player));
        player.Notifier?.SendUserInfo();
        player.Notifier?.SendMessage($"{HennaDeletedMessage} You gained {henna.CancelCount} {TemplateName(henna)}.");
    }

    /// <summary>The henna table of the datapack.</summary>
    private Hennas Hennas => _services.Data.Registries.Hennas;

    /// <summary>Spends an Adena fee and adds the change of the money stack to the update, when there is a fee.</summary>
    private static void SpendAdena(Player player, long fee, List<ItemUpdate> changes)
    {
        if (fee <= 0)
        {
            return;
        }

        if (player.Inventory.FindByItemId(ItemTemplate.AdenaId) is { } adena)
        {
            player.ReduceAdena(fee);
            changes.Add(new ItemUpdate(adena, adena.Count > 0 ? ItemUpdateKind.Modified : ItemUpdateKind.Removed));
        }
    }

    private string TemplateName(Henna henna) =>
        _services.Data.Items.Find(henna.DyeItemId)?.Name ?? henna.DyeName;
}
