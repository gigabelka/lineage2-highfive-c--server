#nullable enable
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

/// <summary>
/// What the formulas read from a skill. The skill itself is `Skill` (M6a); this is the part the combat formulas use, so the
/// formulas can be tested with a fake and the skill class implements the same members when it lands.
/// </summary>
/// <remarks>
/// The reference's <c>getPower(attacker, target, …)</c> adds the two HP-link effects, which need the effect list. The port asks the skill for it, so
/// the M6a skill is the only place that knows about those effects.
/// </remarks>
public interface IFormulaSkill
{
    /// <summary>The power, as the datapack writes it, before the player and monster variants are chosen.</summary>
    double Power { get; }

    /// <summary>The power a hit gets against the kind of target: the monster variant against a monster, the player one against a player.</summary>
    double GetPower(bool isPvP, bool isPvE);

    /// <summary>The power for an attacker and a target, which the HP-link effects modify. A null attacker gives <see cref="GetPower(bool, bool)"/>.</summary>
    double GetPower(Creature? attacker, Creature? target, bool isPvP, bool isPvE);

    bool IsMagic { get; }

    bool IsDebuff { get; }

    bool IsPassive { get; }

    bool IsToggle { get; }

    /// <summary>A static skill is a skill the game gives a creature by its nature, which skill mastery does not affect.</summary>
    bool IsStatic { get; }

    /// <summary>An active skill is cast by the player. A passive or a toggle is not.</summary>
    bool IsActive { get; }

    /// <summary>Whether the skill has an effect that harms its target, which the magic-affect roll is made for.</summary>
    bool HasNegativeEffect { get; }

    /// <summary>Whether the skill goes through a shield. A skill that ignores it is never blocked.</summary>
    bool IgnoreShield { get; }

    /// <summary>Whether the skill's effects last only as long as the skill does, so the servitor halving applies to them.</summary>
    bool IsAbnormalInstant { get; }

    /// <summary>The cast range, in units. A physical skill with a longer range than melee is not reflected.</summary>
    int CastRange { get; }

    /// <summary>The element of the skill, or -1 when it has none.</summary>
    int Element { get; }

    /// <summary>The power the element adds to the skill.</summary>
    int ElementPower { get; }

    /// <summary>The magic level of the skill, or -1 when the datapack gives none.</summary>
    int MagicLevel { get; }

    /// <summary>The bonus that each level above the target adds to the effect's chance, in per cent.</summary>
    double LvlBonusRate { get; }

    /// <summary>The chance the effect has to land, before the modifiers, or -1 for a skill that always lands.</summary>
    int ActivateRate { get; }

    /// <summary>The lowest and highest chance an effect of the skill can have, in per cent.</summary>
    double MinChance { get; }

    double MaxChance { get; }

    /// <summary>The characteristic the effect's chance is measured against, or null when the skill has none.</summary>
    BaseStat? BasicProperty { get; }

    /// <summary>The chance of a blow, in per cent, before the characteristics.</summary>
    double BlowChance { get; }

    /// <summary>The critical rate the skill gives, before the strength.</summary>
    double BaseCritRate { get; }

    /// <summary>The trait the skill's attack has.</summary>
    TraitType TraitType { get; }

    /// <summary>The abnormal time of the skill, in seconds as the datapack writes it, or -1 for an effect that lasts for ever.</summary>
    int AbnormalTime { get; }
}
