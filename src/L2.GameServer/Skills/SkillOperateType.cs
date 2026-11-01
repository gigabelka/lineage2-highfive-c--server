#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/SkillOperateType.java (the ten operate types, and the questions the skill asks of them) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Skills;

/// <summary>
/// How a skill is executed, from the datapack's <c>operateType</c>. It is not what the skill does: that comes from its effects. The predicates answer
/// three different questions with overlapping sets, so each has its own method: <see cref="IsActive"/>, <see cref="IsContinuous"/> and
/// <see cref="IsChanneling"/>.
/// </summary>
public enum SkillOperateType
{
    /// <summary>Instant effect.</summary>
    A1,

    /// <summary>Continuous, with an instant component.</summary>
    A2,

    /// <summary>Instant, with a continuous component.</summary>
    A3,

    /// <summary>A special recovery herb, with a fixed item and skill id.</summary>
    A4,

    /// <summary>Continuous active, ticking, which channels.</summary>
    Ca1,

    /// <summary>Continuous active, a variant that channels.</summary>
    Ca5,

    /// <summary>Dual or aura variant.</summary>
    Da1,

    /// <summary>Dual or aura variant, continuous.</summary>
    Da2,

    /// <summary>Passive.</summary>
    P,

    /// <summary>Toggle.</summary>
    T,
}

/// <summary>The datapack names of <see cref="SkillOperateType"/>, and the questions the skill asks of its operate type.</summary>
public static class SkillOperateTypes
{
    /// <summary>The datapack names, in the reference's order.</summary>
    public static readonly DatapackNames<SkillOperateType> Datapack = new(["A1", "A2", "A3", "A4", "CA1", "CA5", "DA1", "DA2", "P", "T"]);

    /// <summary>An active skill is cast by the player: every type but a passive and a toggle.</summary>
    public static bool IsActive(this SkillOperateType type) => type is SkillOperateType.A1 or SkillOperateType.A2 or SkillOperateType.A3
        or SkillOperateType.A4 or SkillOperateType.Ca1 or SkillOperateType.Ca5 or SkillOperateType.Da1 or SkillOperateType.Da2;

    /// <summary>A continuous skill keeps its effects for their duration: A2, A4 and DA2. A3 is continuous for itself only, see <see cref="IsSelfContinuous"/>.</summary>
    public static bool IsContinuous(this SkillOperateType type) => type is SkillOperateType.A2 or SkillOperateType.A4 or SkillOperateType.Da2;

    /// <summary>A self-continuous skill keeps its effects on the caster: A3.</summary>
    public static bool IsSelfContinuous(this SkillOperateType type) => type == SkillOperateType.A3;

    /// <summary>A passive skill has no cast and is known for as long as the character knows it: P.</summary>
    public static bool IsPassive(this SkillOperateType type) => type == SkillOperateType.P;

    /// <summary>A toggle is switched on and off by the player: T.</summary>
    public static bool IsToggle(this SkillOperateType type) => type == SkillOperateType.T;

    /// <summary>A channelling skill ticks while the caster stays in it: CA1 and CA5.</summary>
    public static bool IsChanneling(this SkillOperateType type) => type is SkillOperateType.Ca1 or SkillOperateType.Ca5;
}
