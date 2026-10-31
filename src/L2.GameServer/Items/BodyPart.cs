#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/enums/BodyPart.java (the masks, the names and the paperdoll slot of each part) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Characters;

namespace L2.GameServer.Items;

/// <summary>
/// The parts of the body an item fits, as the datapack names them in the <c>bodypart</c> set. The value is the reference's mask, which the item list
/// writes. A part that the reference maps to no slot of its own is resolved by <see cref="PaperdollSlots"/>.
/// </summary>
[Flags]
public enum BodyPart
{
    None = 0x0000,
    Underwear = 0x0001,
    REar = 0x0002,
    LEar = 0x0004,
    LREar = 0x0006,
    Neck = 0x0008,
    RFinger = 0x0010,
    LFinger = 0x0020,
    LRFinger = 0x0030,
    Head = 0x0040,
    RHand = 0x0080,
    LHand = 0x0100,
    Gloves = 0x0200,
    Chest = 0x0400,
    Legs = 0x0800,
    Feet = 0x1000,
    Back = 0x2000,
    LRHand = 0x4000,
    FullArmor = 0x8000,
    Hair = 0x010000,
    AllDress = 0x020000,
    Hair2 = 0x040000,
    HairAll = 0x080000,
    RBracelet = 0x100000,
    LBracelet = 0x200000,
    Deco = 0x400000,
    Belt = 0x10000000,
}

/// <summary>The names of the body parts and the paperdoll slots they take.</summary>
public static class BodyParts
{
    private static readonly Dictionary<string, BodyPart> ByName = new(StringComparer.Ordinal)
    {
        ["none"] = BodyPart.None,
        ["underwear"] = BodyPart.Underwear,
        ["shirt"] = BodyPart.Underwear,
        ["rear"] = BodyPart.REar,
        ["lear"] = BodyPart.LEar,
        ["rear;lear"] = BodyPart.LREar,
        ["neck"] = BodyPart.Neck,
        ["rfinger"] = BodyPart.RFinger,
        ["lfinger"] = BodyPart.LFinger,
        ["rfinger;lfinger"] = BodyPart.LRFinger,
        ["head"] = BodyPart.Head,
        ["rhand"] = BodyPart.RHand,
        ["lhand"] = BodyPart.LHand,
        ["gloves"] = BodyPart.Gloves,
        ["chest"] = BodyPart.Chest,
        ["legs"] = BodyPart.Legs,
        ["feet"] = BodyPart.Feet,
        ["back"] = BodyPart.Back,
        ["lrhand"] = BodyPart.LRHand,
        ["fullarmor"] = BodyPart.FullArmor,
        ["onepiece"] = BodyPart.FullArmor,
        ["hair"] = BodyPart.Hair,
        ["alldress"] = BodyPart.AllDress,
        ["hair2"] = BodyPart.Hair2,
        ["hairall"] = BodyPart.HairAll,
        ["dhair"] = BodyPart.HairAll,
        ["rbracelet"] = BodyPart.RBracelet,
        ["lbracelet"] = BodyPart.LBracelet,
        ["deco1"] = BodyPart.Deco,
        ["talisman"] = BodyPart.Deco,
        ["belt"] = BodyPart.Belt,
        ["waist"] = BodyPart.Belt,
    };

    /// <summary>The body part a datapack name stands for, or null when the name is not one of the reference's.</summary>
    public static BodyPart? FromName(string name) => ByName.TryGetValue(name, out var part) ? part : null;

    /// <summary>
    /// The paperdoll slots an item of this body part can be worn in, in the order the reference tries them. A part with one slot gives that slot. A
    /// pair of rings or earrings gives both slots, the right one first. The two-handed weapon and the armour that covers the whole body take the slot
    /// the reference maps them to. The empty list is returned for a part that is worn nowhere.
    /// </summary>
    public static int[] PaperdollSlots(this BodyPart part) => part switch
    {
        BodyPart.Underwear => [Paperdoll.Under],
        BodyPart.REar => [Paperdoll.Rear],
        BodyPart.LEar => [Paperdoll.Lear],
        BodyPart.LREar => [Paperdoll.Rear, Paperdoll.Lear],
        BodyPart.Neck => [Paperdoll.Neck],
        BodyPart.RFinger => [Paperdoll.Rfinger],
        BodyPart.LFinger => [Paperdoll.Lfinger],
        BodyPart.LRFinger => [Paperdoll.Rfinger, Paperdoll.Lfinger],
        BodyPart.Head => [Paperdoll.Head],
        BodyPart.RHand or BodyPart.LRHand => [Paperdoll.RightHand],
        BodyPart.LHand => [Paperdoll.LeftHand],
        BodyPart.Gloves => [Paperdoll.Gloves],
        BodyPart.Chest or BodyPart.FullArmor or BodyPart.AllDress => [Paperdoll.Chest],
        BodyPart.Legs => [Paperdoll.Legs],
        BodyPart.Feet => [Paperdoll.Feet],
        BodyPart.Back => [Paperdoll.Cloak],
        BodyPart.Hair or BodyPart.HairAll => [Paperdoll.Hair],
        BodyPart.Hair2 => [Paperdoll.Hair2],
        BodyPart.RBracelet => [Paperdoll.RBracelet],
        BodyPart.LBracelet => [Paperdoll.LBracelet],
        BodyPart.Deco => [Paperdoll.Deco1],
        BodyPart.Belt => [Paperdoll.Belt],
        _ => [],
    };
}
