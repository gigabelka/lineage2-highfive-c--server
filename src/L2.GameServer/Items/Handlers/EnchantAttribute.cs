#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/items/EnchantAttribute.java (using an elemental stone makes it the character's active
// attribute item and opens the attribute selection) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Items.Handlers;

/// <summary>
/// An elemental stone. Using it makes it the character's active attribute item and asks the client to choose the item to raise; the client answers with
/// <c>RequestExEnchantItemAttribute</c>. The reference refuses the use while a cast is running and while another enchant is in progress. The class carries
/// the <c>Handler</c> suffix to satisfy CA1711; the key it registers is the reference's name, <c>EnchantAttribute</c>.
/// </summary>
public sealed class EnchantAttributeHandler : IItemHandler
{
    /// <summary>The line the reference sends while another enchant is running; the scroll's handler sends the same one.</summary>
    public const string AlreadyEnchantingMessage = "Another enchantment is in progress. Complete the previous task, then try again.";

    public IReadOnlyList<string> Keys => ["EnchantAttribute"];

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

        player.SetActiveEnchantAttrItemId(item.ObjectId);
        player.Notifier?.SendAttributeEnchantChoice(item);
        return true;
    }
}
