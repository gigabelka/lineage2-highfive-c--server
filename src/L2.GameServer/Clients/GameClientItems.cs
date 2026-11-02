#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{UseItem,RequestEnchantItem,RequestExTryToPutEnchantTargetItem,
// RequestExTryToPutEnchantSupportItem}.java (using an item, and the three steps of an enchant from the client's side) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Items;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>
/// The client's use of its items and its enchant. The reference does the enchant inside <c>RequestEnchantItem</c>; the port keeps the process in
/// <see cref="EnchantAttempt"/> and this file only the packets around it.
/// </summary>
public sealed partial class GameClient
{
    /// <summary>The line the reference sends when an item cannot be used in the character's state.</summary>
    private const string CannotUseItemMessage = "You cannot use this item now.";

    /// <summary>The condition checks an item has needed that the port does not evaluate, so that each one is logged once.</summary>
    private readonly HashSet<string> _uncheckedItemConditions = [];

    /// <summary>
    /// Whether the dice protector of <c>FloodProtector.ini</c> allows another throw, as the reference's dice handler reads it from its client.
    /// </summary>
    internal bool CanRollDice() => _flood.CanRollDice();

    /// <summary>
    /// The client uses an item. A wearable item is put on or taken off; any other item goes to the handler its template names, and an item whose handler the
    /// port does not have is logged and does nothing. The reference also refuses a use while trading, in a store, while fishing and during a cast; the port
    /// has no trading, store or fishing, and a cast is not a reason to refuse a use here.
    /// </summary>
    internal void UseItem(int objectId, bool ctrlPressed)
    {
        var player = Player;
        if (player is null || !_flood.CanUseItem())
        {
            return;
        }

        if (player.Inventory.FindByObjectId(objectId) is not { } item)
        {
            return;
        }

        if (player.IsDead)
        {
            player.Notifier?.SendMessage(CannotUseItemMessage);
            return;
        }

        // The reference checks the conditions of a carried item before it is worn or used; a worn item is not checked again.
        if (!item.IsEquipped && !ConditionsHold(player, item))
        {
            player.Notifier?.SendMessage(CannotUseItemMessage);
            return;
        }

        // An item with a reuse delay, or an item of a shared group another item has used, is refused with the time that is left.
        var reuseDelay = item.Template.ReuseDelayMs;
        var sharedGroup = item.Template.SharedReuseGroup;
        if (reuseDelay > 0)
        {
            var remaining = player.ItemRemainingReuseMs(item.ObjectId);
            if (remaining <= 0 && sharedGroup > 0)
            {
                remaining = player.ReuseDelayOnGroupMs(sharedGroup);
            }

            if (remaining > 0)
            {
                player.Notifier?.SendMessage(ReuseMessage(item.Template.Name, remaining));
                if (sharedGroup > 0)
                {
                    player.Notifier?.SendSharedGroupReuse(item.ItemId, sharedGroup, remaining, reuseDelay);
                }

                return;
            }
        }

        if (item.Template.IsEquipable)
        {
            var changed = item.IsEquipped ? player.Inventory.Unequip(item) : player.Inventory.Equip(item);
            if (changed)
            {
                player.Notifier?.SendItems();
                player.Notifier?.SendUserInfo();
            }

            return;
        }

        var handler = _services.Handlers?.Item.Find(item.Template.Handler);
        if (handler is null)
        {
            if (item.Template.Handler.Length > 0)
            {
                _logger.LogWarning(
                    "The item {ItemId} names the handler {Handler}, which the port does not have; its use is ignored.",
                    item.ItemId,
                    item.Template.Handler);
            }

            return;
        }

        // A used item whose handler reports success starts its reuse delay; the shared group's items are told to the client as well.
        if (handler.OnItemUse(player, item, ctrlPressed) && reuseDelay > 0)
        {
            player.AddItemTimeStamp(item, reuseDelay);
            if (sharedGroup > 0)
            {
                player.Notifier?.SendSharedGroupReuse(item.ItemId, sharedGroup, reuseDelay, reuseDelay);
            }
        }
    }

    /// <summary>
    /// The line the reference sends when an item is still in its reuse delay, with the time that is left: the hours, the minutes and the seconds, as the
    /// reference's <c>reuseData</c> writes them.
    /// </summary>
    internal static string ReuseMessage(string itemName, long remainingMs)
    {
        var hours = remainingMs / 3_600_000;
        var minutes = remainingMs % 3_600_000 / 60_000;
        var seconds = remainingMs / 1000 % 60;
        return hours > 0
            ? $"There are {hours} hour(s) {minutes} minute(s) and {seconds} second(s) remaining in {itemName}'s re-use time."
            : minutes > 0
                ? $"There are {minutes} minute(s) {seconds} second(s) remaining in {itemName}'s re-use time."
                : $"There are {seconds} second(s) remaining in {itemName}'s re-use time.";
    }

    /// <summary>
    /// The client chose the item to enchant with the active scroll. The scroll's checks are run against the item without a support item, as the reference's
    /// target packet does; a refusal clears the enchant state and answers with zero.
    /// </summary>
    internal void TryPutEnchantTarget(int objectId)
    {
        var player = Player;
        if (player is null || objectId == Player.NoObject || player.IsEnchanting)
        {
            return;
        }

        if (player.Inventory.FindByObjectId(player.ActiveEnchantItemId) is not { } scroll)
        {
            return;
        }

        if (player.Inventory.FindByObjectId(objectId) is not { } item)
        {
            return;
        }

        var data = _services.Data;
        var scrollTemplate = data.EnchantItems.Scroll(scroll.ItemId);
        if (scrollTemplate is null
            || !IsEnchantable(item)
            || !EnchantEngine.IsValidFor(scrollTemplate, item, null, data.EnchantItems.Scrolls))
        {
            player.Notifier?.SendMessage(EnchantAttempt.InappropriateMessage);
            player.SetActiveEnchantItemId(Player.NoObject);
            player.Notifier?.SendEnchantTargetResult(0);
            return;
        }

        player.SetEnchanting(_services.Time.GetUtcNow().ToUnixTimeMilliseconds());
        player.Notifier?.SendEnchantTargetResult(objectId);
    }

    /// <summary>
    /// The client chose the support item. It is accepted only once the target is chosen, and only when the scroll fits the target with it. A refusal clears
    /// the support item and answers with zero.
    /// </summary>
    internal void TryPutEnchantSupport(int supportObjectId, int enchantObjectId)
    {
        var player = Player;
        if (player is null || !player.IsEnchanting)
        {
            return;
        }

        var item = player.Inventory.FindByObjectId(enchantObjectId);
        var scroll = player.Inventory.FindByObjectId(player.ActiveEnchantItemId);
        var support = player.Inventory.FindByObjectId(supportObjectId);
        if (item is null || scroll is null || support is null)
        {
            player.Notifier?.SendMessage(EnchantAttempt.InappropriateMessage);
            player.SetActiveEnchantSupportItemId(Player.NoObject);
            return;
        }

        var data = _services.Data;
        var scrollTemplate = data.EnchantItems.Scroll(scroll.ItemId);
        var supportTemplate = data.EnchantItems.Support(support.ItemId);
        if (scrollTemplate is null
            || supportTemplate is null
            || !EnchantEngine.IsValidFor(scrollTemplate, item, supportTemplate, data.EnchantItems.Scrolls))
        {
            player.Notifier?.SendMessage(EnchantAttempt.InappropriateMessage);
            player.SetActiveEnchantSupportItemId(Player.NoObject);
            player.Notifier?.SendEnchantSupportResult(0);
            return;
        }

        player.SetActiveEnchantSupportItemId(support.ObjectId);
        player.Notifier?.SendEnchantSupportResult(support.ObjectId);
    }

    /// <summary>
    /// The client asks for the attempt. <see cref="EnchantAttempt"/> runs the reference's checks and applies the outcome; this method sends the packets and
    /// clears the enchant state, as the reference does at the end of its packet.
    /// </summary>
    internal void RequestEnchant(int objectId)
    {
        var player = Player;
        if (player is null || objectId == Player.NoObject)
        {
            return;
        }

        var result = EnchantAttempt.Run(
            player,
            objectId,
            _services.Data,
            _services.Enchant ?? EnchantSettings.Shipped,
            _services.Time.GetUtcNow().ToUnixTimeMilliseconds(),
            Random.Shared.NextDouble() * 100);
        switch (result.Status)
        {
            case EnchantRequestStatus.Ignored:
                return;

            case EnchantRequestStatus.Reset:
                player.SetActiveEnchantItemId(Player.NoObject);
                return;

            case EnchantRequestStatus.Refused:
                player.Notifier?.SendMessage(result.Message ?? EnchantAttempt.InappropriateMessage);
                player.SetActiveEnchantItemId(Player.NoObject);
                player.Notifier?.SendEnchantResult(EnchantResultCode.Error);
                return;

            default:
                player.Notifier?.SendItemChanges(result.Changes);

                // The client keeps the old enchant of a worn item whose level went up, so the reference sends the whole list as well.
                var target = player.Inventory.FindByObjectId(objectId);
                if (target is { IsEquipped: true } && result.Changes.Any(change => change.Item == target && change.Kind == ItemUpdateKind.Modified))
                {
                    player.Notifier?.SendItems();
                }

                player.Notifier?.SendEnchantResult(result.ResultCode);
                if (result.Message is not null)
                {
                    player.Notifier?.SendMessage(result.Message);
                }

                player.Notifier?.SendUserInfo();
                player.SetActiveEnchantItemId(Player.NoObject);
                return;
        }
    }

    /// <summary>Whether the item may be enchanted: its template allows it and the enchant blacklist does not name it.</summary>
    private bool IsEnchantable(ItemInstance item) => (_services.Enchant ?? EnchantSettings.Shipped).IsEnchantable(item);

    /// <summary>
    /// The client asks for the attribute of the item it chose with the elemental stone it used. <see cref="AttributeEnchant"/> runs the reference's checks and
    /// the roll; this method sends the line, the changes, the power and the character's info, as the reference's packet does.
    /// </summary>
    internal void RequestAttributeEnchant(int objectId)
    {
        var player = Player;
        if (player is null)
        {
            return;
        }

        var result = AttributeEnchant.Run(
            player,
            objectId,
            _services.Data.Elementals,
            _services.Enchant ?? EnchantSettings.Shipped,
            Random.Shared.NextDouble() * 100);
        if (result.Message is not null)
        {
            player.Notifier?.SendMessage(result.Message);
        }

        if (result.Status != AttributeEnchantStatus.Attempted)
        {
            return;
        }

        player.Notifier?.SendItemChanges(result.Changes);
        player.Notifier?.SendAttributeEnchantResult(result.PowerToAdd);
        player.Notifier?.SendUserInfo();
    }

    /// <summary>
    /// The client cancels the enchant it started with a scroll. The reference answers with the error result and clears the active scroll.
    /// </summary>
    internal void CancelEnchant()
    {
        var player = Player;
        if (player is null)
        {
            return;
        }

        player.Notifier?.SendEnchantResult(EnchantResultCode.Error);
        player.SetActiveEnchantItemId(Player.NoObject);
    }

    /// <summary>
    /// Whether the conditions of the item hold for the character. A check the port does not evaluate refuses the use and is logged once, as the port
    /// refuses a skill whose condition it cannot test.
    /// </summary>
    private bool ConditionsHold(Player player, ItemInstance item)
    {
        try
        {
            return ItemConditions.Check(item.Template, player);
        }
        catch (NotSupportedException exception)
        {
            if (_uncheckedItemConditions.Add(exception.Message))
            {
                _logger.LogWarning(
                    "The use of the item {ItemId} needs a condition the port does not evaluate; the use is refused. {Reason}",
                    item.ItemId,
                    exception.Message);
            }

            return false;
        }
    }
}
