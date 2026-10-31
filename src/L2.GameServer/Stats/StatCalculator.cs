#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/Calculator.java (the table of functions of one statistic, kept in order and changed by copying) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.Stats;

/// <summary>
/// The functions of one statistic, in the order they run. The set is never changed in place: adding or removing a function gives a new set, so a set
/// can be shared by any number of creatures, and a creature that changes its functions gets a copy of its own. A creature with no function for a
/// statistic has no calculator, and its statistic is its initial value.
/// </summary>
public sealed class StatCalculator
{
    private static readonly StatFunc[] NoFunctions = [];

    private readonly StatFunc[] _functions;

    private StatCalculator(StatFunc[] functions) => _functions = functions;

    /// <summary>The empty set: a statistic with no function.</summary>
    public static StatCalculator Empty { get; } = new(NoFunctions);

    /// <summary>The number of functions.</summary>
    public int Count => _functions.Length;

    /// <summary>The functions in the order they run. The array is a copy, so the caller can keep it.</summary>
    public IReadOnlyList<StatFunc> Functions => _functions;

    /// <summary>A new set with the function added after the functions of the same or a lower order, as the reference inserts it.</summary>
    public StatCalculator With(StatFunc function)
    {
        var position = 0;
        while (position < _functions.Length && function.Order >= _functions[position].Order)
        {
            position++;
        }

        var functions = new StatFunc[_functions.Length + 1];
        Array.Copy(_functions, 0, functions, 0, position);
        functions[position] = function;
        Array.Copy(_functions, position, functions, position + 1, _functions.Length - position);
        return new StatCalculator(functions);
    }

    /// <summary>
    /// A new set without the functions that <paramref name="owner"/> added, and the statistics of the removed ones. Returns this set when the owner
    /// added none.
    /// </summary>
    public StatCalculator WithoutOwner(object owner, out bool removed)
    {
        var kept = _functions.Where(function => !ReferenceEquals(function.Owner, owner)).ToArray();
        removed = kept.Length != _functions.Length;
        return removed ? (kept.Length == 0 ? Empty : new StatCalculator(kept)) : this;
    }

    /// <summary>Runs every function in order on the initial value.</summary>
    public double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal)
    {
        var value = initVal;
        foreach (var function in _functions)
        {
            value = function.Calc(effector, effected, skill, value);
        }

        return value;
    }
}
