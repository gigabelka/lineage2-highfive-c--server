#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/Buff.java, Debuff.java, DefenceTrait.java, MpConsumePerLevel.java, MaxHp.java, MaxCp.java and AttackTrait.java (the effects whose whole effect is their stat functions, or a defence or attack trait, or the upkeep of a toggle, or the maximum HP and CP) (MIT, Copyright (c) 2013 L2jMobius).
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

/// <summary>
/// The calculation of a maximum statistic, which the datapack gives as its type: DIFF adds the power to the maximum, and PER multiplies the maximum by the power
/// as a percentage of 100 plus. A missing type is DIFF, as the reference's default is.
/// </summary>
internal static class MaxStatTypes
{
    /// <exception cref="InvalidDataException">The type is neither DIFF nor PER.</exception>
    public static bool IsPercent(EffectTemplate template) => template.Parameters.Get("type") switch
    {
        null or "" or "DIFF" => false,
        "PER" => true,
        var other => throw new InvalidDataException($"The type {other} of a maximum statistic is neither DIFF nor PER."),
    };
}

/// <summary>
/// The maximum HP of the creature, changed while the effect lasts: by the power, or by the power's percentage. A heal, which the datapack asks for with its
/// heal parameter, raises the HP by the same amount. When the effect ends, the HP is brought back under the new maximum.
/// </summary>
public sealed class MaxHp : Effect
{
    private readonly bool _heal;
    private readonly bool _percent;
    private readonly double _power;

    /// <exception cref="InvalidDataException">The type is neither DIFF nor PER.</exception>
    public MaxHp(EffectTemplate template)
        : base(template)
    {
        _percent = MaxStatTypes.IsPercent(template);
        _power = _percent ? 1 + (template.Parameters.GetInt("power", 0) / 100.0) : template.Parameters.GetInt("power", 0);
        _heal = template.Parameters.GetBool("heal", false);
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        var currentHp = effected.CurrentHp;
        if (_percent)
        {
            var maxHp = effected.MaxHp;
            effected.Stats.AddFunc(new MulFunc(Stat.MaxHp, 1, this, _power, null));
            if (_heal)
            {
                effected.CurrentHp = Math.Min(currentHp + ((_power - 1) * maxHp), effected.MaxHp);
            }
        }
        else
        {
            effected.Stats.AddFunc(new AddFunc(Stat.MaxHp, 1, this, _power, null));
            if (_heal)
            {
                effected.CurrentHp = Math.Min(currentHp + _power, effected.MaxHp);
            }
        }
    }

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill)
    {
        effected.Stats.RemoveOwner(this);
        if (effected.CurrentHp > effected.MaxHp)
        {
            effected.CurrentHp = effected.MaxHp;
        }
    }
}

/// <summary>
/// The maximum CP of the creature, changed while the effect lasts: by the power, or by the power's percentage. A heal raises the CP by the same amount. When the
/// effect ends, the CP is brought back under the new maximum.
/// </summary>
public sealed class MaxCp : Effect
{
    private readonly bool _heal;
    private readonly bool _percent;
    private readonly double _power;

    /// <exception cref="InvalidDataException">The type is neither DIFF nor PER.</exception>
    public MaxCp(EffectTemplate template)
        : base(template)
    {
        _percent = MaxStatTypes.IsPercent(template);
        _power = _percent ? 1 + (template.Parameters.GetInt("power", 0) / 100.0) : template.Parameters.GetInt("power", 0);
        _heal = template.Parameters.GetBool("heal", false);
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        var currentCp = effected.CurrentCp;
        if (_percent)
        {
            var maxCp = effected.MaxCp;
            effected.Stats.AddFunc(new MulFunc(Stat.MaxCp, 1, this, _power, null));
            if (_heal)
            {
                effected.CurrentCp = Math.Min(currentCp + ((_power - 1) * maxCp), effected.MaxCp);
            }
        }
        else
        {
            effected.Stats.AddFunc(new AddFunc(Stat.MaxCp, 1, this, _power, null));
            if (_heal)
            {
                effected.CurrentCp = Math.Min(currentCp + _power, effected.MaxCp);
            }
        }
    }

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill)
    {
        effected.Stats.RemoveOwner(this);
        if (effected.CurrentCp > effected.MaxCp)
        {
            effected.CurrentCp = effected.MaxCp;
        }
    }
}

/// <summary>
/// The attack trait of the creature, raised while the effect lasts: each entry of the datapack names a trait class and the percentage by which the attack
/// counts more as that trait. The traits are taken back when the effect ends.
/// </summary>
public sealed class AttackTrait : Effect
{
    private readonly IReadOnlyList<(TraitType Trait, float Multiplier)> _traits;

    /// <exception cref="InvalidDataException">An entry is not a trait name of the datapack.</exception>
    public AttackTrait(EffectTemplate template)
        : base(template)
    {
        var traits = new List<(TraitType Trait, float Multiplier)>();
        foreach (var name in template.Parameters.Names)
        {
            traits.Add((TraitTypes.Datapack.Parse(name), (template.Parameters.GetFloat(name, 0f) + 100f) / 100f));
        }

        _traits = traits;
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        foreach (var (trait, multiplier) in _traits)
        {
            effected.Stats.AddAttackTrait(trait, multiplier);
        }
    }

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill)
    {
        foreach (var (trait, multiplier) in _traits)
        {
            effected.Stats.RemoveAttackTrait(trait, multiplier);
        }
    }
}
