#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/Buff.java, Debuff.java, DefenceTrait.java and MpConsumePerLevel.java (the effects whose whole effect is their stat functions, or a defence trait, or the upkeep of a toggle) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Stats;

namespace L2.GameServer.Effects;

/// <summary>
/// A buff: its stat functions are its effect. It keeps running on each tick only while its skill is a passive or a toggle; any other buff ends with its time.
/// </summary>
public sealed class Buff(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override bool OnActionTime(Creature effector, Creature effected, Skill skill) => skill.IsPassive || skill.IsToggle;
}

/// <summary>A debuff: a buff of the harmful kind. Its stat functions are its whole effect, as the reference's Debuff class has none of its own.</summary>
public sealed class Debuff(EffectTemplate template) : Effect(template)
{
}

/// <summary>
/// A defence trait: the creature resists a trait class by the percent its datapack gives, and a value of 100 or more makes it immune. Each entry of the
/// effect is a trait name and its value, and the resistance is added when the effect starts and taken back when it ends.
/// </summary>
public sealed class DefenceTrait : Effect
{
    private readonly IReadOnlyList<(TraitType Trait, float Multiplier)> _traits;

    /// <exception cref="InvalidDataException">An entry is not a trait name of the datapack.</exception>
    public DefenceTrait(EffectTemplate template)
        : base(template)
    {
        var traits = new List<(TraitType Trait, float Multiplier)>();
        foreach (var name in template.Parameters.Names)
        {
            var value = template.Parameters.GetFloat(name, 0f);
            if (value == 0)
            {
                continue;
            }

            traits.Add((TraitTypes.Datapack.Parse(name), (value + 100f) / 100f));
        }

        _traits = traits;
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        foreach (var (trait, multiplier) in _traits)
        {
            effected.Stats.AddDefenceTrait(trait, multiplier);
        }
    }

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill)
    {
        foreach (var (trait, multiplier) in _traits)
        {
            effected.Stats.RemoveDefenceTrait(trait, multiplier);
        }
    }
}

/// <summary>
/// The upkeep of a toggle that costs MP on each tick: the power, times the ticks, times the level of the creature. A creature that cannot pay it loses the
/// toggle, and a dead one keeps none.
/// </summary>
public sealed class MpConsumePerLevel(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override bool OnActionTime(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return false;
        }

        var consume = _power * TicksMultiplier(effected) * ((effected.Level - 1) / 7.5);
        if (consume > effected.CurrentMp)
        {
            return false;
        }

        effected.ReduceCurrentMp(consume);
        return skill.IsToggle;
    }
}
