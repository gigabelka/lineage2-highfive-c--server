#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/enums/FlyType.java (the kinds of flight a skill gives its target) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Skills;

/// <summary>The kind of flight a skill gives its target, from the datapack's <c>flyType</c>.</summary>
public enum FlyType
{
    /// <summary>The target is thrown up into the air.</summary>
    ThrowUp,

    /// <summary>The target is thrown away along the ground.</summary>
    ThrowHorizontal,

    /// <summary>A flight with no effect. The reference keeps it for the datapack's placeholder.</summary>
    Dummy,

    /// <summary>The caster charges the target.</summary>
    Charge,
}

/// <summary>The datapack names of <see cref="FlyType"/>.</summary>
public static class FlyTypes
{
    /// <summary>The datapack names, in the reference's order.</summary>
    public static readonly DatapackNames<FlyType> Datapack = new(["THROW_UP", "THROW_HORIZONTAL", "DUMMY", "CHARGE"]);
}
