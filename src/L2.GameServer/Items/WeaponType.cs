#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/type/WeaponType.java (the classes of weapon, and the trait each one attacks with) and entity/item/enums/ShotType.java (the three shots of a creature) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Stats;

namespace L2.GameServer.Items;

/// <summary>
/// The class of a weapon, and of a creature's attack when it has no weapon. The order is the reference's. A bow and a crossbow are ranged; the
/// formulas read the class, so an attack with them takes the bow damage and the bow reuse.
/// </summary>
public enum WeaponType
{
    Sword,
    Blunt,
    Dagger,
    Bow,
    Pole,
    None,
    Dual,
    Etc,
    Fist,
    DualFist,
    FishingRod,
    Rapier,
    AncientSword,
    Crossbow,
    Flag,
    OwnThing,
    DualDagger,
}

/// <summary>The helpers of <see cref="WeaponType"/> that the formulas read.</summary>
public static class WeaponTypes
{
    /// <summary>The trait an attack with the weapon class has. The fishing rod, the flag and the other items without a class have none.</summary>
    public static TraitType TraitOf(this WeaponType type) => type switch
    {
        WeaponType.Sword => TraitType.Sword,
        WeaponType.Blunt => TraitType.Blunt,
        WeaponType.Dagger => TraitType.Dagger,
        WeaponType.Bow => TraitType.Bow,
        WeaponType.Pole => TraitType.Pole,
        WeaponType.Dual => TraitType.Dual,
        WeaponType.Etc => TraitType.Etc,
        WeaponType.Fist => TraitType.Fist,
        WeaponType.DualFist => TraitType.DualFist,
        WeaponType.Rapier => TraitType.Rapier,
        WeaponType.AncientSword => TraitType.AncientSword,
        WeaponType.Crossbow => TraitType.Crossbow,
        WeaponType.DualDagger => TraitType.DualDagger,
        _ => TraitType.None,
    };

    /// <summary>Whether the weapon class is ranged: a bow or a crossbow. The reference checks the two by name in every formula.</summary>
    public static bool IsRanged(this WeaponType type) => type is WeaponType.Bow or WeaponType.Crossbow;
}

/// <summary>
/// The shot an attack or a spell can charge. A charged shot is spent by the next attack or spell and changes its damage; the items that give
/// them come with M9a.
/// </summary>
public enum ShotType
{
    SoulShot,
    SpiritShot,
    BlessedSpiritShot,
}
