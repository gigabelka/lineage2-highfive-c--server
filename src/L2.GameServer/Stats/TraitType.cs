#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/TraitType.java (the trait of each weapon class, weakness and resistance) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Stats;

/// <summary>
/// The traits of a creature and of an attack. A trait is a weapon class (type 1), a weakness (type 2) or a resistance (type 3). The reference's
/// ordinal is the index of the trait in a creature's trait arrays, so the order is kept.
/// </summary>
public enum TraitType
{
    None,
    Sword,
    Blunt,
    Dagger,
    Pole,
    Fist,
    Bow,
    Etc,
    Unk8,
    Poison,
    Hold,
    Bleed,
    Sleep,
    Shock,
    Derangement,
    BugWeakness,
    AnimalWeakness,
    PlantWeakness,
    BeastWeakness,
    DragonWeakness,
    Paralyze,
    Dual,
    DualFist,
    Boss,
    GiantWeakness,
    ConstructWeakness,
    Death,
    Valakas,
    Anesthesia,
    CriticalPoison,
    RootPhysically,
    RootMagically,
    Rapier,
    Crossbow,
    AncientSword,
    TurnStone,
    Gust,
    PhysicalBlockade,
    Target,
    PhysicalWeakness,
    MagicalWeakness,
    DualDagger,
}

/// <summary>The class of each trait, which decides how a trait combines with the other one.</summary>
public static class TraitTypes
{
    /// <summary>The datapack names, in the reference's order. The reference's <c>UNK_8</c> is the member the port names <c>Unk8</c>.</summary>
    public static readonly DatapackNames<TraitType> Datapack = new(
    [
        "NONE", "SWORD", "BLUNT", "DAGGER", "POLE", "FIST", "BOW", "ETC", "UNK_8", "POISON", "HOLD", "BLEED", "SLEEP", "SHOCK", "DERANGEMENT",
        "BUG_WEAKNESS", "ANIMAL_WEAKNESS", "PLANT_WEAKNESS", "BEAST_WEAKNESS", "DRAGON_WEAKNESS", "PARALYZE", "DUAL", "DUALFIST", "BOSS",
        "GIANT_WEAKNESS", "CONSTRUCT_WEAKNESS", "DEATH", "VALAKAS", "ANESTHESIA", "CRITICAL_POISON", "ROOT_PHYSICALLY", "ROOT_MAGICALLY", "RAPIER",
        "CROSSBOW", "ANCIENTSWORD", "TURN_STONE", "GUST", "PHYSICAL_BLOCKADE", "TARGET", "PHYSICAL_WEAKNESS", "MAGICAL_WEAKNESS", "DUALDAGGER",
    ]);

    /// <summary>The reference's <c>getType()</c>: 1 for a weapon class, 2 for a weakness, 3 for a resistance, and 0 for the traits that have no class.</summary>
    public static int Kind(this TraitType trait) => trait switch
    {
        TraitType.Sword or TraitType.Blunt or TraitType.Dagger or TraitType.Pole or TraitType.Fist or TraitType.Bow or TraitType.Etc
            or TraitType.Dual or TraitType.DualFist or TraitType.Rapier or TraitType.Crossbow or TraitType.AncientSword or TraitType.DualDagger => 1,
        TraitType.BugWeakness or TraitType.AnimalWeakness or TraitType.PlantWeakness or TraitType.BeastWeakness or TraitType.DragonWeakness
            or TraitType.GiantWeakness or TraitType.ConstructWeakness or TraitType.Valakas or TraitType.Anesthesia => 2,
        TraitType.Poison or TraitType.Hold or TraitType.Bleed or TraitType.Sleep or TraitType.Shock or TraitType.Derangement or TraitType.Paralyze
            or TraitType.Boss or TraitType.Death or TraitType.CriticalPoison or TraitType.RootPhysically or TraitType.RootMagically
            or TraitType.TurnStone or TraitType.Gust or TraitType.PhysicalBlockade or TraitType.Target or TraitType.PhysicalWeakness
            or TraitType.MagicalWeakness => 3,
        _ => 0,
    };
}
