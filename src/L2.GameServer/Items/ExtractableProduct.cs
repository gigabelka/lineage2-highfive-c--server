#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/holders/ExtractableProduct.java (the fields of one item that a capsule or an extractable item gives) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Items;

/// <summary>
/// One item that a capsule (<c>capsuled_items</c>) gives: its id, the count range it gives, its chance in percent, and the enchant range of the item.
/// </summary>
public sealed record ExtractableProduct(int Id, long MinCount, long MaxCount, double Chance, int MinEnchant, int MaxEnchant);
