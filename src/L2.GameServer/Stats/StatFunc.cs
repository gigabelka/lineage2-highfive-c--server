#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/AbstractFunction.java, FuncAdd, FuncSub, FuncMul, FuncDiv, FuncSet and FuncShare (the function of a calculator, and the five generic ones) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.Stats;

/// <summary>
/// A condition that decides whether a function applies. The datapack's conditions come with M6; the functions read them through this interface, so
/// a function with no condition applies at once.
/// </summary>
public interface IStatCondition
{
    bool Test(Creature effector, Creature? effected, IFormulaSkill? skill);
}

/// <summary>
/// One step of a statistic's chain. A function reads the value the steps before it left, and returns the value it leaves. The order decides where it
/// stands: a lower order runs first, and functions of the same order run in no particular order.
/// </summary>
/// <param name="stat">The statistic the function changes.</param>
/// <param name="order">Where the function runs in the chain. Set functions are at 0, multiplications at 20, additions at 30 and the enchant HP at 40.</param>
/// <param name="owner">What added the function: an item, a skill, an effect. <see cref="Stats.CreatureStats.RemoveOwner"/> removes every function of an owner.</param>
/// <param name="value">The number the function uses.</param>
/// <param name="applyCondition">The condition that decides whether the function applies, or null for a function that always applies.</param>
public abstract class StatFunc(Stat stat, int order, object? owner, double value, IStatCondition? applyCondition)
{
    public Stat Stat { get; } = stat;

    public int Order { get; } = order;

    public object? Owner { get; } = owner;

    public double Value { get; } = value;

    public IStatCondition? ApplyCondition { get; } = applyCondition;

    /// <summary>Whether the function's condition holds, which is always the case for a function without one.</summary>
    protected bool Applies(Creature effector, Creature? effected, IFormulaSkill? skill) =>
        ApplyCondition is null || ApplyCondition.Test(effector, effected, skill);

    /// <summary>Runs the function on the value the chain has so far.</summary>
    public abstract double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal);
}

/// <summary>Adds the function's value to the running value.</summary>
public sealed class AddFunc(Stat stat, int order, object? owner, double value, IStatCondition? applyCondition)
    : StatFunc(stat, order, owner, value, applyCondition)
{
    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal) =>
        Applies(effector, effected, skill) ? initVal + Value : initVal;
}

/// <summary>Subtracts the function's value from the running value.</summary>
public sealed class SubFunc(Stat stat, int order, object? owner, double value, IStatCondition? applyCondition)
    : StatFunc(stat, order, owner, value, applyCondition)
{
    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal) =>
        Applies(effector, effected, skill) ? initVal - Value : initVal;
}

/// <summary>Multiplies the running value by the function's value.</summary>
public sealed class MulFunc(Stat stat, int order, object? owner, double value, IStatCondition? applyCondition)
    : StatFunc(stat, order, owner, value, applyCondition)
{
    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal) =>
        Applies(effector, effected, skill) ? initVal * Value : initVal;
}

/// <summary>
/// Divides the running value by the function's value. A zero value gives infinity, or NaN for a zero running value, as the reference's double
/// division does: the reference's catch for it never runs, because a double division does not throw.
/// </summary>
public sealed class DivFunc(Stat stat, int order, object? owner, double value, IStatCondition? applyCondition)
    : StatFunc(stat, order, owner, value, applyCondition)
{
    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal) =>
        Applies(effector, effected, skill) ? initVal / Value : initVal;
}

/// <summary>Replaces the running value with the function's value.</summary>
public sealed class SetFunc(Stat stat, int order, object? owner, double value, IStatCondition? applyCondition)
    : StatFunc(stat, order, owner, value, applyCondition)
{
    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal) =>
        Applies(effector, effected, skill) ? Value : initVal;
}

/// <summary>
/// Adds a share of the master's statistic to a servitor's. The share is the function's value times the master's value of the same statistic, so a
/// servitor inherits a fraction of its owner's HP, attack or critical rate. Only a servitor gets it, and a servitor with no owner gets nothing.
/// </summary>
public sealed class ShareFunc(Stat stat, int order, object? owner, double value, IStatCondition? applyCondition)
    : StatFunc(stat, order, owner, value, applyCondition)
{
    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal)
    {
        if (Applies(effector, effected, skill) && effector.IsServitor && effector is Summon summon && summon.Owner is { } master)
        {
            return initVal + (BaseValue(Stat, master) * Value);
        }

        return initVal;
    }

    /// <summary>The master's value of the statistic, read the way the reference reads it: without a target and without a skill.</summary>
    public static double BaseValue(Stat stat, Player master) => stat switch
    {
        Stat.MaxHp => master.MaxHp,
        Stat.MaxMp => master.MaxMp,
        Stat.PowerAttack => master.PAtk(null),
        Stat.MagicAttack => master.MAtk(null, null),
        Stat.PowerDefence => master.PDef(null),
        Stat.MagicDefence => master.MDef(null, null),
        Stat.CriticalRate => master.CriticalHit(null, null),
        Stat.PowerAttackSpeed => master.PAtkSpd,
        Stat.MagicAttackSpeed => master.MAtkSpd,
        _ => master.CalcStat(stat, 0, null, null),
    };
}

/// <summary>
/// A function whose calculation is written in code, such as the base curves of the characteristics. The reference writes each as its own class
/// with a singleton; the port keeps one class and passes the calculation in, because each curve is one line.
/// </summary>
public sealed class CurveFunc(Stat stat, int order, CurveFunc.Calculation calculation)
    : StatFunc(stat, order, owner: null, value: 0, applyCondition: null)
{
    /// <summary>The calculation of a curve. It gets the effector, which is the creature whose statistic is read.</summary>
    public delegate double Calculation(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal);

    public override double Calc(Creature effector, Creature? effected, IFormulaSkill? skill, double initVal) =>
        calculation(effector, effected, skill, initVal);
}
