#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/effects/EffectFlag.java (the effect flags, in the reference's order) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Effects;

/// <summary>
/// A mechanical consequence of an effect, such as being rooted or stunned. An effect sets one bit in a creature's mask: the bit is 1 shifted by the member's position.
/// </summary>
public enum EffectFlagKind
{
    None,
    ResurrectionSpecial,
    NoblessBlessing,
    SilentMove,
    ProtectionBlessing,
    Relaxing,
    Fear,
    Confused,
    Muted,
    PsychicalMuted,
    PsychicalAttackMuted,
    Passive,
    Disarmed,
    Rooted,
    Sleep,
    Stunned,
    Betrayed,
    Invul,
    Paralyzed,
    BlockResurrection,
    ServitorShare,
    PolearmSingleTarget,
}

/// <summary>The names of the effect flags, which the effect handlers name in code.</summary>
public static class EffectFlagNames
{
    /// <summary>The datapack names of <see cref="EffectFlagKind"/>, in the reference's order, one for each member.</summary>
    public static readonly DatapackNames<EffectFlagKind> Datapack = new(
    [
        "NONE",
        "RESURRECTION_SPECIAL",
        "NOBLESS_BLESSING",
        "SILENT_MOVE",
        "PROTECTION_BLESSING",
        "RELAXING",
        "FEAR",
        "CONFUSED",
        "MUTED",
        "PSYCHICAL_MUTED",
        "PSYCHICAL_ATTACK_MUTED",
        "PASSIVE",
        "DISARMED",
        "ROOTED",
        "SLEEP",
        "STUNNED",
        "BETRAYED",
        "INVUL",
        "PARALYZED",
        "BLOCK_RESURRECTION",
        "SERVITOR_SHARE",
        "POLEARM_SINGLE_TARGET",
    ]);
}
