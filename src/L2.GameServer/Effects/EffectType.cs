#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/effects/EffectType.java (the effect types, in the reference's order) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Effects;

/// <summary>
/// What an effect does, as the reference classifies it. The category of a skill is derived from the types of its effects, not from one field.
/// </summary>
public enum EffectType
{
    Aggression,
    Buff,
    CharmOfLuck,
    ChatBlock,
    Cpheal,
    Debuff,
    Dispel,
    DispelBySlot,
    DmgOverTime,
    DmgOverTimePercent,
    DeathLink,
    FakeDeath,
    Fear,
    Fishing,
    FishingStart,
    Hate,
    Heal,
    HpDrain,
    MagicalAttack,
    ManahealByLevel,
    ManahealPercent,
    Mute,
    NevitsHourglass,
    NoblesseBlessing,
    None,
    Paralyze,
    PhysicalAttack,
    PhysicalAttackHpLink,
    RebalanceHp,
    RefuelAirship,
    Relaxing,
    Resurrection,
    ResurrectionSpecial,
    Root,
    Sleep,
    StealAbnormal,
    Stun,
    Summon,
    SummonPet,
    SummonNpc,
    Teleport,
    TeleportToTarget,
}

/// <summary>The datapack names of the effect types. The effect handlers name their type in code, not in the datapack.</summary>
public static class EffectTypes
{
    /// <summary>The datapack names of <see cref="EffectType"/>, in the reference's order, one for each member.</summary>
    public static readonly DatapackNames<EffectType> Datapack = new(
    [
        "AGGRESSION",
        "BUFF",
        "CHARM_OF_LUCK",
        "CHAT_BLOCK",
        "CPHEAL",
        "DEBUFF",
        "DISPEL",
        "DISPEL_BY_SLOT",
        "DMG_OVER_TIME",
        "DMG_OVER_TIME_PERCENT",
        "DEATH_LINK",
        "FAKE_DEATH",
        "FEAR",
        "FISHING",
        "FISHING_START",
        "HATE",
        "HEAL",
        "HP_DRAIN",
        "MAGICAL_ATTACK",
        "MANAHEAL_BY_LEVEL",
        "MANAHEAL_PERCENT",
        "MUTE",
        "NEVITS_HOURGLASS",
        "NOBLESSE_BLESSING",
        "NONE",
        "PARALYZE",
        "PHYSICAL_ATTACK",
        "PHYSICAL_ATTACK_HP_LINK",
        "REBALANCE_HP",
        "REFUEL_AIRSHIP",
        "RELAXING",
        "RESURRECTION",
        "RESURRECTION_SPECIAL",
        "ROOT",
        "SLEEP",
        "STEAL_ABNORMAL",
        "STUN",
        "SUMMON",
        "SUMMON_PET",
        "SUMMON_NPC",
        "TELEPORT",
        "TELEPORT_TO_TARGET",
    ]);
}
