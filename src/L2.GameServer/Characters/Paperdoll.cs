#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/itemcontainer/Inventory.java (the paperdoll slot numbers) and network/serverpackets/ServerPacket.java (PAPERDOLL_ORDER, the order in which the client reads the worn items) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Characters;

/// <summary>The paperdoll slots, numbered as the reference numbers them. The item table stores the slot in <c>loc_data</c>.</summary>
public static class Paperdoll
{
    public const int Under = 0;
    public const int Head = 1;
    public const int Hair = 2;
    public const int Hair2 = 3;
    public const int Neck = 4;
    public const int RightHand = 5;
    public const int Chest = 6;
    public const int LeftHand = 7;
    public const int Rear = 8;
    public const int Lear = 9;
    public const int Gloves = 10;
    public const int Legs = 11;
    public const int Feet = 12;
    public const int Rfinger = 13;
    public const int Lfinger = 14;
    public const int LBracelet = 15;
    public const int RBracelet = 16;
    public const int Deco1 = 17;
    public const int Deco2 = 18;
    public const int Deco3 = 19;
    public const int Deco4 = 20;
    public const int Deco5 = 21;
    public const int Deco6 = 22;
    public const int Cloak = 23;
    public const int Belt = 24;
    public const int TotalSlots = 25;

    /// <summary>
    /// The slots in the order the client reads them in the character list. The reference lists the right hand twice, at positions 8 and 15; the
    /// port keeps the array as the reference has it, so the packet is the reference's.
    /// </summary>
    public static readonly int[] ReadOrder =
    [
        Under, Rear, Lear, Neck, Rfinger, Lfinger, Head, RightHand, LeftHand, Gloves, Chest, Legs, Feet, Cloak, RightHand, Hair, Hair2,
        RBracelet, LBracelet, Deco1, Deco2, Deco3, Deco4, Deco5, Deco6, Belt,
    ];
}
