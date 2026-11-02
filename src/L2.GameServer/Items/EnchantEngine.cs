#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/RequestEnchantItem.java (the validation, the chance and the four outcomes of an item enchant, without the packets) and entity/item/enchant/EnchantScroll.java (calculateSuccess) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Items;

/// <summary>What an enchant attempt did. <see cref="Error"/> changes nothing; <see cref="SafeFailure"/> keeps the level; <see cref="BlessedFailure"/> takes it to zero; <see cref="Failure"/> destroys the item.</summary>
public enum EnchantOutcome
{
    Error,
    Success,
    SafeFailure,
    BlessedFailure,
    Failure,
}

/// <summary>
/// One enchant attempt: the validation of the scroll against the item, the chance of the scroll's group plus the scroll's and the support item's bonus,
/// and the outcome it applies to the item. The reference does this inside its <c>RequestEnchantItem</c> packet; the port keeps the process apart, so that
/// it can be checked without a client and called by any caller that has a scroll.
/// </summary>
public static class EnchantEngine
{
    /// <summary>
    /// Attempts the enchant. The scroll and the support item are the caller's to spend; the target is changed here on a success and on a failure that is
    /// not safe.
    /// </summary>
    /// <param name="player">The character that enchants.</param>
    /// <param name="target">The item to enchant, which must be in the character's inventory or on its paperdoll.</param>
    /// <param name="scroll">The scroll, from <see cref="EnchantItemData"/>.</param>
    /// <param name="support">The support item used with it, or null.</param>
    /// <param name="scrolls">Every scroll of the datapack, for the rule that an item named by one scroll's list cannot be enchanted by another.</param>
    /// <param name="groups">The chance tables.</param>
    /// <param name="settings">The blacklist and the over-enchant switch.</param>
    /// <param name="roll">A number from 0 to 100, as the reference draws once for the attempt.</param>
    public static EnchantOutcome TryEnchant(
        Player player,
        ItemInstance target,
        EnchantScroll scroll,
        EnchantSupportItem? support,
        IEnumerable<EnchantScroll> scrolls,
        EnchantItemGroups groups,
        EnchantSettings settings,
        double roll)
    {
        if (!player.Inventory.Items.Contains(target) || !settings.IsEnchantable(target))
        {
            return EnchantOutcome.Error;
        }

        if (!IsValidFor(scroll, target, support, scrolls))
        {
            return EnchantOutcome.Error;
        }

        if (settings.DisableOverEnchanting && target.EnchantLevel == scroll.MaxEnchant)
        {
            return EnchantOutcome.Error;
        }

        if (ChanceOf(scroll, target, groups) is not { } chance)
        {
            return EnchantOutcome.Error;
        }

        var finalChance = Math.Min(chance + scroll.BonusRate + (support?.BonusRate ?? 0), 100);
        if (roll < finalChance)
        {
            // The reference raises the level only when the scroll's own table gives a chance: some armour can succeed past +20 without a level.
            if (chance > 0)
            {
                target.EnchantLevel++;
                player.RefreshEnchant4Skill(target);
                player.RefreshPenalties();
            }

            return EnchantOutcome.Success;
        }

        if (scroll.IsSafe)
        {
            return EnchantOutcome.SafeFailure;
        }

        // A failure that is not safe takes the item off, whether it is blessed or destroyed, as the reference's packet does.
        if (target.IsEquipped)
        {
            player.Inventory.Unequip(target);
        }

        if (scroll.IsBlessed)
        {
            target.EnchantLevel = 0;
            player.RefreshEnchant4Skill(target);
            player.RefreshPenalties();
            return EnchantOutcome.BlessedFailure;
        }

        player.Inventory.DestroyItem(target, target.Count);
        return EnchantOutcome.Failure;
    }

    /// <summary>
    /// The chance of the scroll's group for the item: the scroll's own group, or the group the file gives the item in the scroll's list, which picks the
    /// item group and its range for the item's current enchant level. Null when the data has no group for it.
    /// </summary>
    /// <exception cref="InvalidDataException">The scroll names a scroll group the file does not define, or the group names an item group it does not define.</exception>
    public static double? ChanceOf(EnchantScroll scroll, ItemInstance target, EnchantItemGroups groups)
    {
        var scrollGroupId = scroll.Items.TryGetValue(target.ItemId, out var own) ? own : scroll.ScrollGroupId;
        if (groups.ScrollGroup(scrollGroupId) is not { } scrollGroup)
        {
            return null;
        }

        var rate = scrollGroup.RateFor(target.Template);
        if (rate is null || groups.ItemGroup(rate.GroupName) is not { } itemGroup)
        {
            return null;
        }

        return itemGroup.ChanceAt(target.EnchantLevel);
    }

    /// <summary>
    /// Whether the scroll may be used on the item: the scroll's own checks, and the rule that a scroll naming no item takes every item of its grade
    /// except the ones another scroll's list names. The client's target and support checks ask the same question before the attempt is made.
    /// </summary>
    public static bool IsValidFor(EnchantScroll scroll, ItemInstance target, EnchantSupportItem? support, IEnumerable<EnchantScroll> scrolls) =>
        scroll.IsValid(target, support) && ScrollTakesItem(scroll, target, scrolls);

    /// <summary>
    /// A scroll that names no item takes every item of its grade, except the ones another scroll's list names: that item belongs to the other scroll.
    /// </summary>
    private static bool ScrollTakesItem(EnchantScroll scroll, ItemInstance target, IEnumerable<EnchantScroll> scrolls)
    {
        if (scroll.Items.Count > 0)
        {
            return scroll.Items.ContainsKey(target.ItemId);
        }

        return !scrolls.Any(other => other.Id != scroll.Id && other.Items.ContainsKey(target.ItemId));
    }
}
