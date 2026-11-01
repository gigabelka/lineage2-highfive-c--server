#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{SendWareHouseDepositList,SendWareHouseWithDrawList}.java (the deposit
// into and the withdrawal from the warehouse the character has open) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Items;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>
/// The client's deposit into and withdrawal from the warehouse it has open. The port opens the window from an administrative command, because the sandbox
/// has no warehouse keeper NPC; once it is open, the client's own packets work as the reference's do. The fee of a freight deposit is not charged, because
/// the port has no package packet that would charge it.
/// </summary>
public sealed partial class GameClient
{
    /// <summary>The line the reference sends when the transaction flood protector refuses a deposit or a withdrawal.</summary>
    private const string TooFastMessage = "You are depositing items too fast.";

    /// <summary>The line the reference sends when the warehouse has no room for the deposit.</summary>
    private const string WarehouseFullMessage = "You have exceeded the quantity that can be inputted.";

    /// <summary>The line the reference sends when the inventory has no room for the withdrawal.</summary>
    private const string InventoryFullMessage = "Your inventory is full.";

    /// <summary>The line the reference sends when the withdrawal is heavier than the character can carry.</summary>
    private const string TooHeavyMessage = "You have exceeded the weight limit.";

    /// <summary>The line the reference sends when it cancels an active enchant because the warehouse was used.</summary>
    private const string EnchantCancelledMessage = "You have cancelled the enchanting process.";

    /// <summary>
    /// The client deposits items into the warehouse it has open. The list is checked whole before anything moves: every item must be carried, and the
    /// warehouse must have a place for each new stack. An item that cannot be deposited (worn, quest, not depositable, or the active enchant item) is
    /// skipped, as the reference skips it.
    /// </summary>
    internal void DepositToWarehouse(IReadOnlyList<WarehouseTransfer> transfers)
    {
        var player = Player;
        if (player is null || player.ActiveWarehouse is not { } warehouse)
        {
            return;
        }

        if (!_flood.CanPerformTransaction())
        {
            player.Notifier?.SendMessage(TooFastMessage);
            return;
        }

        if (player.ActiveEnchantItemId != Player.NoObject || player.ActiveEnchantSupportItemId != Player.NoObject)
        {
            player.Notifier?.SendMessage(EnchantCancelledMessage);
            player.Notifier?.SendEnchantResult(EnchantResultCode.Error);
            player.SetActiveEnchantItemId(Player.NoObject);
            return;
        }

        var isPrivate = warehouse is PlayerWarehouse;
        long slots = 0;
        foreach (var transfer in transfers)
        {
            if (player.Inventory.FindByObjectId(transfer.ObjectId) is not { } item || transfer.Count < 1)
            {
                return;
            }

            if (item.Template.Stackable)
            {
                if (warehouse.FindByItemId(item.ItemId) is null)
                {
                    slots++;
                }
            }
            else
            {
                slots += transfer.Count;
            }
        }

        if (!warehouse.ValidateCapacity(slots))
        {
            player.Notifier?.SendMessage(WarehouseFullMessage);
            return;
        }

        var changes = new List<ItemUpdate>();
        foreach (var transfer in transfers)
        {
            if (player.Inventory.FindByObjectId(transfer.ObjectId) is not { } item || !CanDeposit(player, item, isPrivate))
            {
                continue;
            }

            var moved = player.Inventory.TransferItem(item, transfer.Count, warehouse);
            if (moved is null)
            {
                continue;
            }

            changes.Add(new ItemUpdate(item, player.Inventory.Items.Contains(item) ? ItemUpdateKind.Modified : ItemUpdateKind.Removed));
        }

        player.Notifier?.SendItemChanges(changes);
        player.Notifier?.SendUserInfo();
    }

    /// <summary>
    /// The client withdraws items from the warehouse it has open. The list is checked whole before anything moves: every item must be there in the count
    /// asked for, the inventory must have a place for each new stack, and the character must be able to carry the weight.
    /// </summary>
    internal void WithdrawFromWarehouse(IReadOnlyList<WarehouseTransfer> transfers)
    {
        var player = Player;
        if (player is null || player.ActiveWarehouse is not { } warehouse)
        {
            return;
        }

        if (!_flood.CanPerformTransaction())
        {
            player.Notifier?.SendMessage(TooFastMessage);
            return;
        }

        if (player.ActiveEnchantItemId != Player.NoObject || player.ActiveEnchantSupportItemId != Player.NoObject)
        {
            player.Notifier?.SendMessage(EnchantCancelledMessage);
            player.Notifier?.SendEnchantResult(EnchantResultCode.Error);
            player.SetActiveEnchantItemId(Player.NoObject);
            return;
        }

        long weight = 0;
        long slots = 0;
        foreach (var transfer in transfers)
        {
            if (warehouse.FindByObjectId(transfer.ObjectId) is not { } item || transfer.Count < 1 || item.Count < transfer.Count)
            {
                _logger.LogWarning(
                    "{Character} ({ObjectId}) tried to withdraw an item of the warehouse that it does not hold in the count asked for.",
                    player.Name,
                    player.ObjectId);
                return;
            }

            weight += (long)item.Template.Weight * transfer.Count;
            if (item.Template.Stackable)
            {
                if (player.Inventory.FindByItemId(item.ItemId) is null)
                {
                    slots++;
                }
            }
            else
            {
                slots += transfer.Count;
            }
        }

        if (player.NonQuestItemCount + slots > player.InventoryLimit)
        {
            player.Notifier?.SendMessage(InventoryFullMessage);
            return;
        }

        if (player.MaxLoad > 0 && player.Inventory.Weight + weight > player.MaxLoad)
        {
            player.Notifier?.SendMessage(TooHeavyMessage);
            return;
        }

        var changes = new List<ItemUpdate>();
        foreach (var transfer in transfers)
        {
            if (warehouse.FindByObjectId(transfer.ObjectId) is not { } item || item.Count < transfer.Count)
            {
                continue;
            }

            var moved = warehouse.TransferItem(item, transfer.Count, player.Inventory);
            if (moved is null)
            {
                continue;
            }

            changes.Add(new ItemUpdate(moved, moved.Count > transfer.Count ? ItemUpdateKind.Modified : ItemUpdateKind.New));
        }

        player.Notifier?.SendItemChanges(changes);
        player.Notifier?.SendUserInfo();
    }

    /// <summary>
    /// Whether an item may be deposited: it is carried, not worn, not a quest item, the template allows a deposit of that kind, and it is not one of the
    /// items of an enchant in progress, as the reference's <c>isDepositable</c> and <c>isAvailable</c> check them.
    /// </summary>
    private static bool CanDeposit(Player player, ItemInstance item, bool privateWarehouse) =>
        !item.IsEquipped
        && !item.Template.QuestItem
        && item.Template.CanBeDeposited(privateWarehouse)
        && item.ObjectId != player.ActiveEnchantItemId
        && item.ObjectId != player.ActiveEnchantSupportItemId;
}
