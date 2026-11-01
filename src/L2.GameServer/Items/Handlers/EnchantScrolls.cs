#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/items/EnchantScrolls.java (the use of an enchant scroll opens the item selection) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Items.Handlers;

/// <summary>
/// An enchant scroll. Using it makes it the character's active enchant item and asks the client to choose the item to enchant; the client answers with
/// <c>RequestExTryToPutEnchantTargetItem</c> and then <c>RequestEnchantItem</c>. The reference refuses the use while the character is mounted, which the port
/// has no mounting for, and while a cast is running.
/// </summary>
public sealed class EnchantScrolls : IItemHandler
{
    /// <summary>The line the reference sends while another enchant is running.</summary>
    public const string AlreadyEnchantingMessage = "Another enchantment is in progress. Complete the previous task, then try again.";

    /// <summary>The line the reference sends when the item selection opens.</summary>
    public const string SelectItemMessage = "Select the item to enchant.";

    public IReadOnlyList<string> Keys => ["EnchantScrolls"];

    public bool OnItemUse(Player player, ItemInstance item, bool forceUse)
    {
        if (player.IsCastingNow)
        {
            return false;
        }

        if (player.IsEnchanting)
        {
            player.Notifier?.SendMessage(AlreadyEnchantingMessage);
            return false;
        }

        player.SetActiveEnchantItemId(item.ObjectId);
        player.Notifier?.SendEnchantChoice(item.ItemId);
        player.Notifier?.SendMessage(SelectItemMessage);
        return true;
    }
}
