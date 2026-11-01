#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/RequestEnchantItem.java (the checks around the attempt, the spending of
// the scroll and the support item, and the result the client is sent) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Items;

/// <summary>What a <c>RequestEnchantItem</c> did, and so what the client is told. The four cases are the reference's paths through the packet.</summary>
public enum EnchantRequestStatus
{
    /// <summary>The scroll is not an enchant scroll: the reference returns without changing anything.</summary>
    Ignored,

    /// <summary>The request changed nothing and the client is told nothing; the active enchant item is cleared.</summary>
    Reset,

    /// <summary>The request was refused before the scroll was spent: the active enchant item is cleared and the client gets the error result.</summary>
    Refused,

    /// <summary>The attempt was made: the scroll, and the support item when one was chosen, are spent, and the outcome is applied to the target.</summary>
    Attempted,
}

/// <summary>The result codes of the reference's <c>EnchantResult</c> packet.</summary>
public enum EnchantResultCode
{
    /// <summary>The level went up.</summary>
    Success = 0,

    /// <summary>The item was destroyed and its crystals were given. The port never sends it, because it gives no crystals.</summary>
    Crystals = 1,

    /// <summary>The request was refused.</summary>
    Error = 2,

    /// <summary>A blessed scroll failed and the level became zero.</summary>
    BlessedFailure = 3,

    /// <summary>A scroll that is neither safe nor blessed failed and the item was destroyed.</summary>
    Destruction = 4,

    /// <summary>A safe scroll failed and the level was kept.</summary>
    SafeFailure = 5,
}

/// <summary>The result of <see cref="EnchantAttempt.Run"/>: the status, the outcome, the changes to report and the line the client is shown.</summary>
public sealed record EnchantAttemptResult(
    EnchantRequestStatus Status,
    EnchantOutcome Outcome,
    string? Message,
    IReadOnlyList<ItemUpdate> Changes)
{
    /// <summary>The code of the <c>EnchantResult</c> packet the outcome is told with.</summary>
    public EnchantResultCode ResultCode => Outcome switch
    {
        EnchantOutcome.Success => EnchantResultCode.Success,
        EnchantOutcome.SafeFailure => EnchantResultCode.SafeFailure,
        EnchantOutcome.BlessedFailure => EnchantResultCode.BlessedFailure,
        EnchantOutcome.Failure => EnchantResultCode.Destruction,
        _ => EnchantResultCode.Error,
    };

    /// <summary>Nothing happened and nothing is sent.</summary>
    public static EnchantAttemptResult Ignored { get; } = new(EnchantRequestStatus.Ignored, EnchantOutcome.Error, null, []);

    /// <summary>The active enchant item is cleared, and nothing is sent.</summary>
    public static EnchantAttemptResult Reset { get; } = new(EnchantRequestStatus.Reset, EnchantOutcome.Error, null, []);

    /// <summary>A refusal before the scroll was spent, with the line the client is shown.</summary>
    public static EnchantAttemptResult Refused(string message) => new(EnchantRequestStatus.Refused, EnchantOutcome.Error, message, []);
}

/// <summary>
/// One <c>RequestEnchantItem</c> of a client: the scroll the character chose with <c>UseItem</c>, the support item it chose with the extended packet, and
/// the target the client names. The checks are the reference's, in its order, including the two-second delay between choosing the target and asking for the
/// attempt that its anti-automation check enforces. The port has no punishment for that check, so a request that comes too soon is refused.
/// <para>
/// The crystals of a destroyed item are not given back, because the port has no crystal economy; the reference's <c>EnchantResult</c> for that case is
/// still the destruction's. The client's messages are the port's lines, since the port has no system-message packet.
/// </para>
/// </summary>
public static class EnchantAttempt
{
    /// <summary>The reference's minimum time between choosing the target and asking for the attempt, in milliseconds.</summary>
    public const long MinimumDelayMilliseconds = 2000;

    /// <summary>The line the reference sends when the item or the scroll is gone.</summary>
    public const string CancelledMessage = "You have cancelled the enchanting process.";

    /// <summary>The line the reference sends when the scroll does not fit the item.</summary>
    public const string InappropriateMessage = "Inappropriate enchant conditions.";

    /// <summary>The line of the anti-automation refusal.</summary>
    public const string TooSoonMessage = "The enchant was refused because the item was chosen too recently.";

    /// <summary>The line of a safe failure.</summary>
    public const string SafeFailureMessage = "The enchant failed; the enchant level of the item was kept.";

    /// <summary>The line of a blessed failure.</summary>
    public const string BlessedFailureMessage = "The blessed enchant failed; the enchant value of the item became 0.";

    /// <summary>
    /// Runs the request. The scroll and the support item are the character's active ones, and the target is named by its object id. The roll is drawn by the
    /// caller, in the reference's range of zero to one hundred.
    /// </summary>
    public static EnchantAttemptResult Run(
        Player player,
        int targetObjectId,
        GameData data,
        EnchantSettings settings,
        long now,
        double roll)
    {
        var inventory = player.Inventory;
        var target = inventory.FindByObjectId(targetObjectId);
        var scroll = inventory.FindByObjectId(player.ActiveEnchantItemId);
        if (target is null || scroll is null)
        {
            return EnchantAttemptResult.Refused(CancelledMessage);
        }

        // A scroll that is not in EnchantItemData is not an enchant scroll: the reference returns and leaves the character as it was.
        if (data.EnchantItems.Scroll(scroll.ItemId) is not { } scrollTemplate)
        {
            return EnchantAttemptResult.Ignored;
        }

        EnchantSupportItem? supportTemplate = null;
        var support = player.ActiveEnchantSupportItemId == 0 ? null : inventory.FindByObjectId(player.ActiveEnchantSupportItemId);
        if (support is not null)
        {
            supportTemplate = data.EnchantItems.Support(support.ItemId);
            if (supportTemplate is null)
            {
                return EnchantAttemptResult.Reset;
            }
        }

        var scrolls = data.EnchantItems.Scrolls;
        if (!EnchantEngine.IsValidFor(scrollTemplate, target, supportTemplate, scrolls)
            || (settings.DisableOverEnchanting && target.EnchantLevel == scrollTemplate.MaxEnchant))
        {
            return EnchantAttemptResult.Refused(InappropriateMessage);
        }

        if (player.ActiveEnchantTimestamp == 0 || now - player.ActiveEnchantTimestamp < MinimumDelayMilliseconds)
        {
            return EnchantAttemptResult.Refused(TooSoonMessage);
        }

        // The scroll, and the support item when one was chosen, are spent before the outcome is drawn, as in the reference.
        var changes = new List<ItemUpdate>(3);
        inventory.DestroyItem(scroll, 1);
        changes.Add(new ItemUpdate(scroll, scroll.Count > 0 ? ItemUpdateKind.Modified : ItemUpdateKind.Removed));
        if (support is not null)
        {
            inventory.DestroyItem(support, 1);
            changes.Add(new ItemUpdate(support, support.Count > 0 ? ItemUpdateKind.Modified : ItemUpdateKind.Removed));
        }

        var levelBefore = target.EnchantLevel;
        var outcome = EnchantEngine.TryEnchant(player, target, scrollTemplate, supportTemplate, scrolls, data.EnchantGroups, settings, roll);
        switch (outcome)
        {
            case EnchantOutcome.Success:
                if (target.EnchantLevel != levelBefore)
                {
                    changes.Add(new ItemUpdate(target, ItemUpdateKind.Modified));
                }

                return new EnchantAttemptResult(EnchantRequestStatus.Attempted, outcome, null, changes);

            case EnchantOutcome.BlessedFailure:
                changes.Add(new ItemUpdate(target, ItemUpdateKind.Modified));
                return new EnchantAttemptResult(EnchantRequestStatus.Attempted, outcome, BlessedFailureMessage, changes);

            case EnchantOutcome.SafeFailure:
                return new EnchantAttemptResult(EnchantRequestStatus.Attempted, outcome, SafeFailureMessage, changes);

            case EnchantOutcome.Failure:
                changes.Add(new ItemUpdate(target, ItemUpdateKind.Removed));
                return new EnchantAttemptResult(EnchantRequestStatus.Attempted, outcome, null, changes);

            default:
                // The last check failed after the scroll was spent: the reference reports it as the error result, and the scroll stays spent.
                return new EnchantAttemptResult(EnchantRequestStatus.Attempted, EnchantOutcome.Error, InappropriateMessage, changes);
        }
    }
}
