#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/RequestExRemoveItemAttribute.java (the price of taking an elemental
// attribute off an item) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.Items;

/// <summary>
/// The price of releasing an elemental attribute, as the reference's <c>RequestExRemoveItemAttribute.getPrice</c> reads it: by the crystal grade, with a
/// weapon costing more than a piece of armour. The reference keeps the last price in a field and reads no price for the grades below S, so a lower-grade
/// item there costs what the previous item cost; the port returns zero for those grades instead.
/// </summary>
public static class ElementalRelease
{
    /// <summary>The Adena the release of one attribute costs, or zero for a grade the reference does not price.</summary>
    public static long PriceOf(ItemInstance item)
    {
        var weapon = item.IsWeapon;
        return item.Template.CrystalType.ToUpperInvariant() switch
        {
            "S" => weapon ? 50_000 : 40_000,
            "S80" => weapon ? 100_000 : 80_000,
            "S84" => weapon ? 200_000 : 160_000,
            _ => 0,
        };
    }

    /// <summary>
    /// Takes an attribute off an item, as the reference's packet does: a worn item loses the attribute's function before the attribute goes. The caller
    /// charges the price and tells the client.
    /// </summary>
    /// <returns>Whether the item had the attribute and lost it.</returns>
    public static bool Release(Player player, ItemInstance item, int element)
    {
        if (item.GetElemental(element) is not { } attribute)
        {
            return false;
        }

        if (item.IsEquipped)
        {
            attribute.RemoveBonus(player);
        }

        return item.ClearElement(element);
    }
}
