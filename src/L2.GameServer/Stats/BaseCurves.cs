#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/formulas/FuncMaxHpMul, FuncMaxCpMul, FuncMaxMpMul, FuncPAtkMod, FuncMAtkMod, FuncPDefMod, FuncMDefMod, FuncAtkCritical, FuncMAtkCritical, FuncAtkAccuracy, FuncAtkEvasion, FuncPAtkSpeed, FuncMAtkSpeed and FuncMoveSpeed, and from mechanics/stats/Formulas.java (addFuncsToNewCharacter and getStdNPCCalculators) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

/// <summary>
/// The curves that start every statistic from a creature's characteristics and level: the vitals, the attack and defence, the rates and the speeds.
/// Each one is added at order 1, after the set functions and before the multiplications, as the reference adds them.
/// </summary>
/// <remarks>
/// The reference's physical and magical defence curves subtract the armour the character wears from its base, through the paperdoll. The port keeps the
/// body's defence alone, which <c>docs/combat-and-formulas.md</c> records as a deviation. The henna and armour-set curves of M9b are here.
/// </remarks>
public static class BaseCurves
{
    private const int CurveOrder = 1;

    /// <summary>The curves of a player, in the reference's order of addition. Summons and monsters have a subset of them.</summary>
    public static IReadOnlyList<StatFunc> ForCharacter { get; } =
    [
        MaxHpMul(),
        MaxCpMul(),
        MaxMpMul(),
        PAtkMod(),
        MAtkMod(),
        PDefMod(),
        MDefMod(),
        AtkCritical(),
        MAtkCritical(),
        AtkAccuracy(),
        AtkEvasion(),
        PAtkSpeed(),
        MAtkSpeed(),
        MoveSpeed(),
        new HennaFunc(Stat.StatStr, BaseStat.Strength),
        new HennaFunc(Stat.StatDex, BaseStat.Dexterity),
        new HennaFunc(Stat.StatCon, BaseStat.Constitution),
        new HennaFunc(Stat.StatInt, BaseStat.Intelligence),
        new HennaFunc(Stat.StatWit, BaseStat.Wittiness),
        new HennaFunc(Stat.StatMen, BaseStat.Mentality),
        new ArmorSetFunc(Stat.StatStr, BaseStat.Strength),
        new ArmorSetFunc(Stat.StatDex, BaseStat.Dexterity),
        new ArmorSetFunc(Stat.StatCon, BaseStat.Constitution),
        new ArmorSetFunc(Stat.StatInt, BaseStat.Intelligence),
        new ArmorSetFunc(Stat.StatWit, BaseStat.Wittiness),
        new ArmorSetFunc(Stat.StatMen, BaseStat.Mentality),
    ];

    /// <summary>The curves of a summon: the same as a player's, without CP, henna and armour set.</summary>
    public static IReadOnlyList<StatFunc> ForSummon { get; } =
    [
        MaxHpMul(),
        MaxMpMul(),
        PAtkMod(),
        MAtkMod(),
        PDefMod(),
        MDefMod(),
        AtkCritical(),
        MAtkCritical(),
        AtkAccuracy(),
        AtkEvasion(),
        MoveSpeed(),
        PAtkSpeed(),
        MAtkSpeed(),
    ];

    /// <summary>
    /// The calculators of a monster that has no skill. They are shared by every such monster: the reference gives them one set for all, and the port
    /// does the same, because a calculator that is changed is copied first.
    /// </summary>
    public static IReadOnlyDictionary<Stat, StatCalculator> ForNpc { get; } = BuildNpcSet();

    public static StatFunc MaxHpMul() => Curve(Stat.MaxHp, (effector, _, _, init) => init * effector.BaseBonus(BaseStat.Constitution));

    public static StatFunc MaxCpMul() => Curve(Stat.MaxCp, (effector, _, _, init) => init * effector.BaseBonus(BaseStat.Constitution));

    public static StatFunc MaxMpMul() => Curve(Stat.MaxMp, (effector, _, _, init) => init * effector.BaseBonus(BaseStat.Mentality));

    /// <summary>The physical attack: the base, times the strength multiplier and the level modifier.</summary>
    public static StatFunc PAtkMod() => Curve(Stat.PowerAttack, (effector, _, _, init) => init * effector.BaseBonus(BaseStat.Strength) * effector.LevelMod);

    /// <summary>The magical attack: the base, times the square of the intelligence multiplier and of the level modifier.</summary>
    public static StatFunc MAtkMod() => Curve(Stat.MagicAttack, (effector, _, _, init) =>
    {
        var intelligence = effector.BaseBonus(BaseStat.Intelligence);
        var levelMod = effector.LevelMod;
        return init * (intelligence * intelligence) * (levelMod * levelMod);
    });

    /// <summary>
    /// The physical defence: the base, times the level modifier. The reference takes the base defence of each worn slot away first; the port does not, as
    /// <c>docs/combat-and-formulas.md</c> records.
    /// </summary>
    public static StatFunc PDefMod() => Curve(Stat.PowerDefence, (effector, _, _, init) => init * effector.LevelMod);

    /// <summary>
    /// The magical defence: the base, times the mentality multiplier and the level modifier. The reference takes the base defence of each worn slot away
    /// first; the port does not, as <c>docs/combat-and-formulas.md</c> records.
    /// </summary>
    public static StatFunc MDefMod() => Curve(Stat.MagicDefence, (effector, _, _, init) => init * effector.BaseBonus(BaseStat.Mentality) * effector.LevelMod);

    /// <summary>The critical rate, on the scale of 1000: the base, times the dexterity multiplier and 10.</summary>
    public static StatFunc AtkCritical() => Curve(Stat.CriticalRate, (effector, _, _, init) => init * effector.BaseBonus(BaseStat.Dexterity) * 10);

    /// <summary>
    /// The magical critical rate. A player with no weapon in hand keeps its base, as the reference's CT2 rule says; a monster always gets the wit
    /// multiplier.
    /// </summary>
    public static StatFunc MAtkCritical() => Curve(Stat.MCriticalRate, (effector, _, _, init) =>
        effector is not Player || effector.HasActiveWeapon ? init * effector.BaseBonus(BaseStat.Wittiness) * 10 : init);

    /// <summary>The accuracy: the square root of the dexterity times 6, plus the level, with extra steps above level 69 and 77.</summary>
    public static StatFunc AtkAccuracy() => Curve(Stat.AccuracyCombat, (effector, _, _, init) =>
    {
        var level = effector.Level;
        var value = init + (Math.Sqrt(effector.Dexterity) * 6) + level;
        if (level > 77)
        {
            value += level - 76;
        }

        if (level > 69)
        {
            value += level - 69;
        }

        return value;
    });

    /// <summary>
    /// The evasion. A player gets a steeper term above level 69, which is 20 per cent larger from level 78; a monster gets a flat term of two more above
    /// level 69.
    /// </summary>
    public static StatFunc AtkEvasion() => Curve(Stat.EvasionRate, (effector, _, _, init) =>
    {
        var level = effector.Level;
        var value = init + (Math.Sqrt(effector.Dexterity) * 6) + level;
        if (effector is Player)
        {
            var diff = level - 69.0;
            if (level >= 78)
            {
                diff *= 1.2;
            }

            if (level >= 70)
            {
                value += diff;
            }
        }
        else if (level > 69)
        {
            value += (level - 69) + 2;
        }

        return value;
    });

    /// <summary>The physical attack speed: the base, times the dexterity multiplier.</summary>
    public static StatFunc PAtkSpeed() => Curve(Stat.PowerAttackSpeed, (effector, _, _, init) => init * effector.BaseBonus(BaseStat.Dexterity));

    /// <summary>The magical attack speed: the base, times the wit multiplier.</summary>
    public static StatFunc MAtkSpeed() => Curve(Stat.MagicAttackSpeed, (effector, _, _, init) => init * effector.BaseBonus(BaseStat.Wittiness));

    /// <summary>The movement speed: the base, times the dexterity multiplier.</summary>
    public static StatFunc MoveSpeed() => Curve(Stat.MoveSpeed, (effector, _, _, init) => init * effector.BaseBonus(BaseStat.Dexterity));

    private static CurveFunc Curve(Stat stat, CurveFunc.Calculation calculation) => new CurveFunc(stat, CurveOrder, calculation);

    private static Dictionary<Stat, StatCalculator> BuildNpcSet()
    {
        var curves = new (Stat Stat, StatFunc Function)[]
        {
            (Stat.MaxHp, MaxHpMul()),
            (Stat.MaxMp, MaxMpMul()),
            (Stat.PowerAttack, PAtkMod()),
            (Stat.MagicAttack, MAtkMod()),
            (Stat.PowerDefence, PDefMod()),
            (Stat.MagicDefence, MDefMod()),
            (Stat.CriticalRate, AtkCritical()),
            (Stat.MCriticalRate, MAtkCritical()),
            (Stat.AccuracyCombat, AtkAccuracy()),
            (Stat.EvasionRate, AtkEvasion()),
            (Stat.PowerAttackSpeed, PAtkSpeed()),
            (Stat.MagicAttackSpeed, MAtkSpeed()),
            (Stat.MoveSpeed, MoveSpeed()),
        };
        return curves.GroupBy(curve => curve.Stat).ToDictionary(
            group => group.Key,
            group => group.Aggregate(StatCalculator.Empty, (calculator, curve) => calculator.With(curve.Function)));
    }
}
