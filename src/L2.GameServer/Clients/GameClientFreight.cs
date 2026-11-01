#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{RequestPackageSendableItemList,RequestPackageSend}.java and
// dist/game/data/scripts/handlers/bypass/npc/Freight.java (the recipient list, the sendable items and the package deposit) (MIT, Copyright (c) 2013
// L2jMobius; Freight.java carries the GNU General Public License header, see PLAN.md, Licensing).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Items;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>
/// The client's freight package: the account's other characters, the items it may send, and the deposit itself. The reference opens the recipient list from
/// a freight keeper NPC and refuses a package from a character that is not near one; the sandbox has no such NPC, so the administrative command
/// <c>//warehouse package</c> opens the list and the distance check is not made. The reference also refuses a package from a character with karma unless
/// its configuration allows it; the port has no karma rule for the freight.
/// </summary>
public sealed partial class GameClient
{
    /// <summary>The line the reference sends when the transaction flood protector refuses a package.</summary>
    private const string FreightTooFastMessage = "You are sending freight packages too fast.";

    /// <summary>The line the reference sends when the freight has no room.</summary>
    private const string FreightFullMessage = "You have exceeded the quantity that can be inputted.";

    /// <summary>
    /// The client chose the recipient and asks what it may send: the items it carries that the datapack lets it freight, with the Adena it has. The
    /// reference's <c>RequestPackageSendableItemList</c> does not check the recipient here; the deposit checks it.
    /// </summary>
    internal void SendPackageSendableItems(int recipientObjectId)
    {
        var player = Player;
        if (player is null)
        {
            return;
        }

        var items = player.Inventory.Items.Where(item => CanFreight(player, item)).ToList();
        player.Notifier?.SendPackageSendableList(recipientObjectId, player.Adena, items);
    }

    /// <summary>
    /// The client sends a package. The list is checked whole before anything moves: every item must be carried in the count asked for and freightable,
    /// the recipient must be another character of the account, the recipient's freight must have room, and the character must pay the fee of one place per
    /// item. A recipient in the world receives the package in its own container; an offline one receives rows written straight to the store.
    /// </summary>
    internal void SendPackage(int recipientObjectId, IReadOnlyList<WarehouseTransfer> transfers)
    {
        var player = Player;
        if (player is null || transfers.Count == 0)
        {
            return;
        }

        if (!_flood.CanPerformTransaction())
        {
            player.Notifier?.SendMessage(FreightTooFastMessage);
            return;
        }

        if (player.ActiveEnchantItemId != Player.NoObject || player.ActiveEnchantSupportItemId != Player.NoObject)
        {
            return;
        }

        if (_services.Characters.LoadOthers(player.AccountName, player.ObjectId).All(record => record.ObjectId != recipientObjectId))
        {
            return;
        }

        // The recipient's freight, as the reference's PlayerFreight(objectId): the online character's own container, or the rows of the store.
        var recipient = player.Registry.FindPlayer(recipientObjectId);
        var limit = recipient?.FreightLimit ?? player.Registry.ItemSettings.FreightSlots;
        var existing = recipient is not null ? recipient.Freight.Items : _services.Loader.LoadFreight(recipientObjectId);

        long currentAdena = player.Adena;
        long slots = 0;
        foreach (var transfer in transfers)
        {
            if (player.Inventory.FindByObjectId(transfer.ObjectId) is not { } item || transfer.Count < 1 || transfer.Count > item.Count
                || !CanFreight(player, item))
            {
                _logger.LogWarning(
                    "{Character} ({ObjectId}) tried to send an item of the freight that it does not hold or may not send.",
                    player.Name,
                    player.ObjectId);
                return;
            }

            if (item.ItemId == ItemTemplate.AdenaId)
            {
                currentAdena -= transfer.Count;
            }
            else if (!item.Template.Stackable)
            {
                slots += transfer.Count;
            }
            else if (existing.All(known => known.ItemId != item.ItemId))
            {
                slots++;
            }
        }

        if (existing.Count + slots > limit)
        {
            player.Notifier?.SendMessage(FreightFullMessage);
            return;
        }

        var fee = (long)transfers.Count * player.Registry.ItemSettings.FreightPrice;
        if (currentAdena < fee || !player.ReduceAdena(fee))
        {
            player.Notifier?.SendMessage(NotEnoughAdenaMessage);
            return;
        }

        ItemContainer target = recipient is not null
            ? recipient.Freight
            : new StoredFreight(limit, existing, player.Registry.ObjectIds.Next);
        var changes = new List<ItemUpdate>();
        foreach (var transfer in transfers)
        {
            if (player.Inventory.FindByObjectId(transfer.ObjectId) is not { } item || item.Count < transfer.Count || !CanFreight(player, item))
            {
                continue;
            }

            if (player.Inventory.TransferItem(item, transfer.Count, target) is null)
            {
                continue;
            }

            changes.Add(new ItemUpdate(item, player.Inventory.Items.Contains(item) ? ItemUpdateKind.Modified : ItemUpdateKind.Removed));
        }

        if (recipient is null)
        {
            _services.Loader.SaveFreight(recipientObjectId, target.Items);
        }

        player.Notifier?.SendItemChanges(changes);
        player.Notifier?.SendUserInfo();
    }

    /// <summary>
    /// Whether the character may send an item as a package, as the reference's <c>getAvailableItems(..., feightable)</c> and its
    /// <c>isFreightable</c> decide it: the item is carried rather than worn, it is not a quest item, it is not one of the items of an enchant in progress,
    /// and its template is freightable.
    /// </summary>
    private static bool CanFreight(Player player, ItemInstance item) =>
        item.Location == ItemLocation.Inventory
        && !item.Template.QuestItem
        && item.Template.IsFreightable
        && item.ObjectId != player.ActiveEnchantItemId
        && item.ObjectId != player.ActiveEnchantSupportItemId
        && item.ObjectId != player.ActiveEnchantAttrItemId;
}
