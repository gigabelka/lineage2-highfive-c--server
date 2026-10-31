#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/templates/CreatureTemplate.java (the base values that the calculator of a creature starts from) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;

namespace L2.GameServer.Stats;

/// <summary>
/// The values a creature's statistics start from: the six characteristics, the vitals per level, the attack and defence values, the speeds and the
/// elements. The reference reads them from the template of the creature; the port has a subclass for a monster's template and one for a class's.
/// </summary>
/// <remarks>
/// A value that depends on the level is a method and not a property, because a character's level changes and its base changes with it.
/// </remarks>
public abstract class CreatureBaseStats
{
    public abstract int Strength { get; }

    public abstract int Dexterity { get; }

    public abstract int Constitution { get; }

    public abstract int Intelligence { get; }

    public abstract int Wittiness { get; }

    public abstract int Mentality { get; }

    /// <summary>The maximum HP at a level, before the constitution or mentality multiplier of the function chain.</summary>
    public abstract double HpMax(int level);

    /// <summary>The maximum MP at a level, before the mentality multiplier.</summary>
    public abstract double MpMax(int level);

    /// <summary>The maximum CP at a level, before the constitution multiplier.</summary>
    public abstract double CpMax(int level);

    /// <summary>The HP regeneration at a level, before the level and constitution modifiers.</summary>
    public abstract double HpRegen(int level);

    /// <summary>The MP regeneration at a level, before the level and mentality modifiers.</summary>
    public abstract double MpRegen(int level);

    /// <summary>The CP regeneration at a level, before the level and constitution modifiers.</summary>
    public abstract double CpRegen(int level);

    public abstract double PAtk { get; }

    public abstract double MAtk { get; }

    /// <summary>The physical defence the body gives with nothing worn. A character's paperdoll takes the parts it wears away from it.</summary>
    public abstract double PDef { get; }

    /// <summary>The magical defence the body gives with nothing worn.</summary>
    public abstract double MDef { get; }

    public abstract int CriticalRate { get; }

    public abstract int PAtkSpd { get; }

    public abstract int MAtkSpd { get; }

    /// <summary>The range of a physical attack, in units, when no weapon is worn.</summary>
    public abstract int AtkRange { get; }

    /// <summary>The random part of a physical attack, in per cent, when no weapon is worn.</summary>
    public abstract int RndDam { get; }

    /// <summary>The class of the attack when no weapon is worn.</summary>
    public abstract WeaponType AttackType { get; }

    /// <summary>The shield defence of the body. A monster may have one; a character gets it from its shield.</summary>
    public abstract int ShieldDef { get; }

    /// <summary>The chance of a shield block, before the characteristics.</summary>
    public abstract int ShieldRate { get; }

    /// <summary>The walking speed on the ground, in units per second.</summary>
    public abstract double WalkSpeed { get; }

    /// <summary>The running speed on the ground, in units per second.</summary>
    public abstract double RunSpeed { get; }

    /// <summary>The walking speed in water, in units per second.</summary>
    public abstract double SwimWalkSpeed { get; }

    /// <summary>The running speed in water, in units per second.</summary>
    public abstract double SwimRunSpeed { get; }

    /// <summary>The power of the element of the body's attack, by element. A creature with no element has 0 for every one.</summary>
    public abstract int ElementPower(int element);

    /// <summary>The resistance of the body to an element, by element.</summary>
    public abstract int ElementResistance(int element);
}

/// <summary>The element numbers of the reference: fire, water, wind, earth, holy and dark. An element of -1 is none.</summary>
public static class Elements
{
    public const int None = -1;
    public const int Fire = 0;
    public const int Water = 1;
    public const int Wind = 2;
    public const int Earth = 3;
    public const int Holy = 4;
    public const int Dark = 5;
}
