#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/stat/CreatureStat.java (the calculators of a creature, the chain of a statistic and its lower clamp, and the trait arrays) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.Stats;

/// <summary>
/// The statistics of one creature: one calculator per statistic, and the trait arrays. A statistic is read by running its calculator on its initial
/// value; nothing is cached, so every read is the current value. The functions are added and removed here, and the calculator of a statistic is copied
/// when it changes, so a shared set stays as it is for the creatures that share it.
/// </summary>
public sealed class CreatureStats
{
    /// <summary>The statistics whose value is never below 1 once the chain has run, as the reference clamps them.</summary>
    private static readonly HashSet<Stat> AtLeastOne =
    [
        Stat.MaxHp,
        Stat.MaxMp,
        Stat.MaxCp,
        Stat.MagicDefence,
        Stat.PowerDefence,
        Stat.PowerAttack,
        Stat.MagicAttack,
        Stat.PowerAttackSpeed,
        Stat.MagicAttackSpeed,
        Stat.ShieldDefence,
        Stat.StatCon,
        Stat.StatDex,
        Stat.StatInt,
        Stat.StatMen,
        Stat.StatStr,
        Stat.StatWit,
    ];

    private readonly Creature _owner;
    private readonly StatCalculator[] _calculators = new StatCalculator[StatNames.Count];

    /// <summary>The trait arrays, one slot per trait. The reference never writes them, so they hold their defaults: 1 for the attack and the defence, and no invulnerability.</summary>
    private readonly float[] _attackTraits = Enumerable.Repeat(1f, Enum.GetValues<TraitType>().Length).ToArray();
    private readonly float[] _defenceTraits = Enumerable.Repeat(1f, Enum.GetValues<TraitType>().Length).ToArray();

    /// <summary>The number of attack traits and of defence traits of each class, and the invulnerabilities. The reference counts them, and the port has none, so every count is zero.</summary>
    private readonly int[] _attackTraitsCount = new int[Enum.GetValues<TraitType>().Length];
    private readonly int[] _defenceTraitsCount = new int[Enum.GetValues<TraitType>().Length];
    private readonly int[] _traitsInvul = new int[Enum.GetValues<TraitType>().Length];

    public CreatureStats(Creature owner)
    {
        _owner = owner;
        Array.Fill(_calculators, StatCalculator.Empty);
    }

    /// <summary>The calculator of a statistic, which is shared with the creatures that have the same functions.</summary>
    public StatCalculator CalculatorOf(Stat stat) => _calculators[(int)stat];

    /// <summary>Sets the calculator of a statistic. A set of functions that is shared is set as it is, and is never changed in place.</summary>
    public void SetCalculator(Stat stat, StatCalculator calculator) => _calculators[(int)stat] = calculator;

    /// <summary>Adds a function to its statistic's calculator.</summary>
    public void AddFunc(StatFunc function) => _calculators[(int)function.Stat] = _calculators[(int)function.Stat].With(function);

    /// <summary>Removes every function that <paramref name="owner"/> added, and returns the statistics they changed.</summary>
    public IReadOnlyList<Stat> RemoveOwner(object owner)
    {
        var changed = new List<Stat>();
        for (var index = 0; index < _calculators.Length; index++)
        {
            _calculators[index] = _calculators[index].WithoutOwner(owner, out var removed);
            if (removed)
            {
                changed.Add((Stat)index);
            }
        }

        return changed;
    }

    /// <summary>
    /// The value of a statistic with its functions. A statistic with no function is the initial value, with no clamp: only a statistic that has
    /// functions can be pulled below 1.
    /// </summary>
    /// <param name="stat">The statistic.</param>
    /// <param name="initVal">The value before the functions, which the owner gives from its template.</param>
    /// <param name="target">The creature the statistic is read against, or null when it is read by itself.</param>
    /// <param name="skill">The skill the statistic is read for, or null.</param>
    public double Calc(Stat stat, double initVal, Creature? target, IFormulaSkill? skill)
    {
        var calculator = _calculators[(int)stat];
        if (calculator.Count == 0)
        {
            return initVal;
        }

        var value = calculator.Calc(_owner, target, skill, initVal);
        return value <= 0 && AtLeastOne.Contains(stat) ? 1.0 : value;
    }

    /// <summary>The attack trait of a trait class: how much the creature's attack counts as the trait.</summary>
    public float AttackTrait(TraitType trait) => _attackTraits[(int)trait];

    /// <summary>The defence trait of a trait class: how much the creature resists the trait.</summary>
    public float DefenceTrait(TraitType trait) => _defenceTraits[(int)trait];

    /// <summary>The defence traits of every class, in the order of <see cref="TraitType"/>. The formulas read them as a whole.</summary>
    public IReadOnlyList<float> DefenceTraits => _defenceTraits;

    /// <summary>Whether the creature has an attack trait of the class, from a buff that gives one.</summary>
    public bool HasAttackTrait(TraitType trait) => _attackTraitsCount[(int)trait] > 0;

    /// <summary>
    /// Adds an attack trait of the class, from a buff that makes the creature's attack count as the trait. The multiplier multiplies the attack trait, and the
    /// count of the class goes up, as the reference's <c>AttackTrait</c> effect does when it starts.
    /// </summary>
    public void AddAttackTrait(TraitType trait, float multiplier)
    {
        var index = (int)trait;
        _attackTraits[index] *= multiplier;
        _attackTraitsCount[index]++;
    }

    /// <summary>
    /// Takes back an attack trait that <see cref="AddAttackTrait"/> added with the same multiplier. A count that is already zero is left as it is, as the
    /// reference does.
    /// </summary>
    public void RemoveAttackTrait(TraitType trait, float multiplier)
    {
        var index = (int)trait;
        if (_attackTraitsCount[index] == 0)
        {
            return;
        }

        _attackTraits[index] /= multiplier;
        _attackTraitsCount[index]--;
    }

    /// <summary>Whether the creature has a defence trait of the class, from a buff that gives one.</summary>
    public bool HasDefenceTrait(TraitType trait) => _defenceTraitsCount[(int)trait] > 0;

    /// <summary>Whether the creature cannot be hurt by the trait. The reference counts the invulnerabilities, and the port has none.</summary>
    public bool IsTraitInvul(TraitType trait) => _traitsInvul[(int)trait] > 0;

    /// <summary>
    /// Adds a defence trait of the class, from a buff or a debuff that resists it. A multiplier below 2 scales the resistance; one of 2 or more makes the
    /// creature immune to the trait. The reference's <c>DefenceTrait</c> effect calls this when it starts.
    /// </summary>
    public void AddDefenceTrait(TraitType trait, float multiplier)
    {
        var index = (int)trait;
        if (multiplier < 2f)
        {
            _defenceTraits[index] *= multiplier;
            _defenceTraitsCount[index]++;
        }
        else
        {
            _traitsInvul[index]++;
        }
    }

    /// <summary>
    /// Takes back a defence trait that <see cref="AddDefenceTrait"/> added with the same multiplier. A count that is already zero is left as it is, as the
    /// reference does.
    /// </summary>
    public void RemoveDefenceTrait(TraitType trait, float multiplier)
    {
        var index = (int)trait;
        if (multiplier < 2f)
        {
            if (_defenceTraitsCount[index] == 0)
            {
                return;
            }

            _defenceTraits[index] /= multiplier;
            _defenceTraitsCount[index]--;
        }
        else
        {
            if (_traitsInvul[index] == 0)
            {
                return;
            }

            _traitsInvul[index]--;
        }
    }
}
