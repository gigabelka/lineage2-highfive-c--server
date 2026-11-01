#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/RequestExRemoveItemAttribute.java and
// dist/game/data/scripts/handlers/bypass/npc/ReleaseAttribute.java (the window of the items whose attribute may be released, and the release itself) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;
using L2.GameServer.Stats;

namespace L2.GameServer.Clients;

/// <summary>
/// The client's release of an elemental attribute. The reference opens the window from a merchant's <c>ReleaseAttribute</c> bypass; the sandbox has no such
/// NPC, so the administrative command <c>//releaseattribute</c> opens it. Once open, the client's own release request works as the reference's does.
/// </summary>
public sealed partial class GameClient
{
    /// <summary>The line the reference sends when the price of the release cannot be paid.</summary>
    private const string NotEnoughFundsForReleaseMessage = "You do not have enough funds to cancel this attribute.";

    /// <summary>
    /// Takes one elemental attribute off a carried or worn item, as the reference's <c>RequestExRemoveItemAttribute</c> does: the item must have the
    /// attribute, and the price of the release is charged. A worn item loses the attribute's function with the attribute.
    /// </summary>
    internal void ReleaseAttribute(int objectId, int element)
    {
        var player = Player;
        if (player is null || element is < Elements.Fire or > Elements.Dark)
        {
            return;
        }

        if (player.Inventory.FindByObjectId(objectId) is not { } item || item.GetElemental(element) is null)
        {
            return;
        }

        if (!player.ReduceAdena(ElementalRelease.PriceOf(item)))
        {
            player.Notifier?.SendMessage(NotEnoughFundsForReleaseMessage);
            return;
        }

        if (!ElementalRelease.Release(player, item, element))
        {
            return;
        }

        player.Notifier?.SendUserInfo();
        player.Notifier?.SendItemChanges([new ItemUpdate(item, ItemUpdateKind.Modified)]);
        player.Notifier?.SendMessage(
            $"{Elementals.GetElementName(element)} attribute of {item.Template.Name} has been removed.");
        player.Notifier?.SendAttributeReleaseResult(objectId, element);
    }
}
