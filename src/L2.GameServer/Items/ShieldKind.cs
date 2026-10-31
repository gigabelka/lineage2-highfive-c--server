#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/type/ArmorType.java (the secondary armour a shield block needs: a shield can block, a sigil cannot) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Items;

/// <summary>
/// The item a creature wears in its left hand, as far as a shield block cares. A shield can block; a sigil is armour in the same slot but cannot
/// block. A creature with nothing in its left hand has <see cref="None"/>.
/// </summary>
public enum ShieldKind
{
    None,
    Shield,
    Sigil,
}
