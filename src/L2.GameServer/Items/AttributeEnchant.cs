#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/RequestExEnchantItemAttribute.java (the checks around the attribute
// enchant, the limit each stone reaches, the power it adds and the roll that decides it) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Items;

/// <summary>What a <c>RequestExEnchantItemAttribute</c> did: nothing, a refusal with a line, or an attempt whose roll landed.</summary>
public enum AttributeEnchantStatus
{
    /// <summary>The active stone and the target are gone; the request changed nothing.</summary>
    Cancelled,

    /// <summary>The request was refused before the stone was spent, and the client is shown a line.</summary>
    Refused,

    /// <summary>The stone was spent and the roll was made. <see cref="AttributeEnchantResult.Success"/> says whether the attribute was bestowed.</summary>
    Attempted,
}

/// <summary>The result of <see cref="AttributeEnchant.Run"/>: the status, the roll, the power the attempt would add and the changes to report.</summary>
public sealed record AttributeEnchantResult(
    AttributeEnchantStatus Status,
    bool Success,
    int PowerToAdd,
    string? Message,
    IReadOnlyList<ItemUpdate> Changes);

/// <summary>
/// One attribute enchant of a client: the elemental stone the character used with <c>ExChooseInventoryAttributeItem</c> and the item the client names. The
/// checks are the reference's, in its order. A stone raises an item's attribute by 20 for a weapon the first time and by 5 for each later stone, and by 6
/// for an armour; the value is capped at the highest level of the stone's kind, and a weapon may hold one element while an armour may hold three that are
/// not opposite to each other. The roll decides whether the stone's element is bestowed, with the chance of the stone's kind from <c>Player.ini</c>.
/// <para>
/// The client's messages are the port's lines, since the port has no system-message packet. The reference's punishment for a request on an item of another
/// owner or for the opposite element is a refusal here, because the port has no jail and no item scan.
/// </para>
/// </summary>
public static class AttributeEnchant
{
    /// <summary>The line the reference sends when the request is cancelled or names an item or a stone that is gone.</summary>
    public const string CancelledMessage = "You have cancelled the attribute enchant.";

    /// <summary>The line of an item that cannot receive an attribute.</summary>
    public const string NotElementableMessage = "This item cannot receive an elemental attribute.";

    /// <summary>The line of a weapon that holds another element, or of an armour at its third attribute or with the opposite one.</summary>
    public const string WrongElementMessage = "Another elemental power has already been added to this item; this elemental power cannot be added.";

    /// <summary>The line of a stone the character no longer carries.</summary>
    public const string NotCarriedMessage = "Incorrect item count.";

    /// <summary>The line of a roll that failed.</summary>
    public const string FailedMessage = "You have failed to add elemental power.";

    /// <summary>The largest value a stone of the kind reaches: the weapon's table for a weapon and the armour's for an armour.</summary>
    public static int LimitFor(ItemInstance item, ElementalItemType type)
    {
        var values = item.IsWeapon ? Elementals.WeaponValues : Elementals.ArmorValues;
        return values[type.MaxLevel()];
    }

    /// <summary>
    /// Runs the request. The target is named by its object id, and the stone is the character's active attribute item. The roll is drawn by the caller, in
    /// the reference's range of zero to one hundred.
    /// </summary>
    public static AttributeEnchantResult Run(Player player, int targetObjectId, ElementalAttributeData data, EnchantSettings settings, double roll)
    {
        // The client cancels with an object id of -1, as the reference's 0xFFFFFFFF.
        if (targetObjectId == -1)
        {
            player.SetActiveEnchantAttrItemId(Player.NoObject);
            return new AttributeEnchantResult(AttributeEnchantStatus.Cancelled, false, 0, CancelledMessage, []);
        }

        var inventory = player.Inventory;
        var item = inventory.FindByObjectId(targetObjectId);
        var stone = inventory.FindByObjectId(player.ActiveEnchantAttrItemId);
        if (item is null || stone is null)
        {
            player.SetActiveEnchantAttrItemId(Player.NoObject);
            return new AttributeEnchantResult(AttributeEnchantStatus.Cancelled, false, 0, CancelledMessage, []);
        }

        if (!item.IsElementable)
        {
            player.SetActiveEnchantAttrItemId(Player.NoObject);
            return new AttributeEnchantResult(AttributeEnchantStatus.Refused, false, 0, NotElementableMessage, []);
        }

        if (data.Find(stone.ItemId) is not { } stoneElemental)
        {
            player.SetActiveEnchantAttrItemId(Player.NoObject);
            return new AttributeEnchantResult(AttributeEnchantStatus.Refused, false, 0, CancelledMessage, []);
        }

        // An armour receives the element opposite to the stone's, so that the stone of fire raises the resistance to water.
        var elementToAdd = item.IsArmor ? Elementals.GetOppositeElement(stoneElemental.Element) : stoneElemental.Element;
        var oldElement = item.GetElemental(elementToAdd);
        if (item.IsArmor && oldElement is null && item.Elementals.Count >= 3)
        {
            player.SetActiveEnchantAttrItemId(Player.NoObject);
            return new AttributeEnchantResult(AttributeEnchantStatus.Refused, false, 0, WrongElementMessage, []);
        }

        var elementValue = oldElement?.Value ?? 0;
        var powerToAdd = item.IsWeapon ? (elementValue == 0 ? Elementals.FirstWeaponBonus : Elementals.NextWeaponBonus) : Elementals.ArmorBonus;
        if (item.IsArmor && item.GetElemental(Elementals.GetOppositeElement(elementToAdd)) is not null)
        {
            player.SetActiveEnchantAttrItemId(Player.NoObject);
            return new AttributeEnchantResult(AttributeEnchantStatus.Refused, false, 0, WrongElementMessage, []);
        }

        var limit = LimitFor(item, stoneElemental.Type);
        var newPower = elementValue + powerToAdd;
        if (newPower > limit)
        {
            newPower = limit;
            powerToAdd = limit - elementValue;
        }

        if (powerToAdd <= 0)
        {
            player.SetActiveEnchantAttrItemId(Player.NoObject);
            return new AttributeEnchantResult(AttributeEnchantStatus.Refused, false, 0, CancelledMessage, []);
        }

        if (inventory.GetItemCount(stone.ItemId) <= 0)
        {
            player.SetActiveEnchantAttrItemId(Player.NoObject);
            return new AttributeEnchantResult(AttributeEnchantStatus.Refused, false, powerToAdd, NotCarriedMessage, []);
        }

        var changes = new List<ItemUpdate>(2);
        inventory.DestroyItem(stone, 1);
        changes.Add(new ItemUpdate(stone, stone.Count > 0 ? ItemUpdateKind.Modified : ItemUpdateKind.Removed));

        var success = roll < settings.ElementChance(stoneElemental.Type);
        if (success)
        {
            item.SetElement(elementToAdd, newPower);
            if (item.IsEquipped)
            {
                item.UpdateElementBonus(player);
            }

            changes.Add(new ItemUpdate(item, ItemUpdateKind.Modified));
        }

        player.SetActiveEnchantAttrItemId(Player.NoObject);
        var message = success ? SuccessMessage(item, Elementals.GetElementName(elementToAdd)) : FailedMessage;
        return new AttributeEnchantResult(AttributeEnchantStatus.Attempted, success, powerToAdd, message, changes);
    }

    /// <summary>The line of a bestowed attribute: a weapon gains power, an armour resistance.</summary>
    private static string SuccessMessage(ItemInstance item, string elementName) =>
        item.IsArmor
            ? $"{elementName} resistance has been increased on {item.Template.Name}."
            : $"{elementName} elemental power has been added to {item.Template.Name}.";
}
