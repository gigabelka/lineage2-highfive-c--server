#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/custom/ClassBalanceConfig.java (the per-class multipliers of the combat formulas, read from Custom/ClassBalance.ini) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Data;

/// <summary>
/// The multiplier tables of the classes, one key each. The member names are the keys of <c>Custom/ClassBalance.ini</c>, so the table is read by name
/// and no key is written twice.
/// </summary>
public enum ClassBalanceKey
{
    PveMagicalSkillDamageMultipliers,
    PvpMagicalSkillDamageMultipliers,
    PveMagicalSkillDefenceMultipliers,
    PvpMagicalSkillDefenceMultipliers,
    PveMagicalSkillCriticalChanceMultipliers,
    PvpMagicalSkillCriticalChanceMultipliers,
    PveMagicalSkillCriticalDamageMultipliers,
    PvpMagicalSkillCriticalDamageMultipliers,
    PvePhysicalSkillDamageMultipliers,
    PvpPhysicalSkillDamageMultipliers,
    PvePhysicalSkillDefenceMultipliers,
    PvpPhysicalSkillDefenceMultipliers,
    PvePhysicalSkillCriticalChanceMultipliers,
    PvpPhysicalSkillCriticalChanceMultipliers,
    PvePhysicalSkillCriticalDamageMultipliers,
    PvpPhysicalSkillCriticalDamageMultipliers,
    PvePhysicalAttackDamageMultipliers,
    PvpPhysicalAttackDamageMultipliers,
    PvePhysicalAttackDefenceMultipliers,
    PvpPhysicalAttackDefenceMultipliers,
    PvePhysicalAttackCriticalChanceMultipliers,
    PvpPhysicalAttackCriticalChanceMultipliers,
    PvePhysicalAttackCriticalDamageMultipliers,
    PvpPhysicalAttackCriticalDamageMultipliers,
    PveBlowSkillDamageMultipliers,
    PvpBlowSkillDamageMultipliers,
    PveBlowSkillDefenceMultipliers,
    PvpBlowSkillDefenceMultipliers,
    PveEnergySkillDamageMultipliers,
    PvpEnergySkillDamageMultipliers,
    PveEnergySkillDefenceMultipliers,
    PvpEnergySkillDefenceMultipliers,
    PlayerHealingSkillMultipliers,
    SkillMasteryChanceMultipliers,
    SkillReuseMultipliers,
    ExpAmountMultipliers,
    SpAmountMultipliers,
}

/// <summary>
/// The multipliers of each class, by class id. A class with no entry has 1, as the reference's arrays are filled with 1 before the file is read. The
/// file's entries are <c>classId*value</c>, separated by <c>;</c>, and the class is a number here: the reference also accepts the class's enum name,
/// which the port does not, so such a file is refused with its key and entry.
/// </summary>
public sealed class ClassBalance
{
    /// <summary>The number of class ids the tables cover. The reference's arrays have the same size.</summary>
    public const int ClassCount = 137;

    private readonly float[][] _tables;

    private ClassBalance(float[][] tables) => _tables = tables;

    /// <summary>Every multiplier is 1: the tables of the reference with no file.</summary>
    public static ClassBalance Neutral { get; } = new(Enumerable.Range(0, Enum.GetValues<ClassBalanceKey>().Length).Select(_ => Filled()).ToArray());

    /// <summary>The multiplier of a class in a table. A class id outside the table has 1.</summary>
    public float Multiplier(ClassBalanceKey key, int classId) =>
        classId >= 0 && classId < ClassCount ? _tables[(int)key][classId] : 1f;

    /// <summary>Reads every table from the file. A missing key keeps the tables at 1.</summary>
    /// <exception cref="InvalidDataException">An entry is malformed, or names a class id the tables do not cover.</exception>
    public static ClassBalance From(IniConfigReader reader)
    {
        var tables = new float[Enum.GetValues<ClassBalanceKey>().Length][];
        foreach (var key in Enum.GetValues<ClassBalanceKey>())
        {
            tables[(int)key] = Filled();
            foreach (var entry in reader.GetString(key.ToString(), string.Empty).Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = entry.Split('*', StringSplitOptions.TrimEntries);
                if (parts.Length != 2 || !int.TryParse(parts[0], out var classId) || classId < 0 || classId >= ClassCount
                    || !float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value))
                {
                    throw new InvalidDataException($"{key} has the entry '{entry}', which is not 'classId*value' with a class id from 0 to {ClassCount - 1}.");
                }

                tables[(int)key][classId] = value;
            }
        }

        return new ClassBalance(tables);
    }

    private static float[] Filled()
    {
        var table = new float[ClassCount];
        Array.Fill(table, 1f);
        return table;
    }
}
