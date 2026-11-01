#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/BaseStat.java (the bonus table of each base attribute, read from statBonus.xml) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;
using L2.Commons.Xml;
using L2.GameServer.Documents;

namespace L2.GameServer.Data;

/// <summary>The six base attributes. Each one scales the stats the reference's <c>BaseStat</c> names for it.</summary>
public enum BaseStat
{
    Strength,
    Intelligence,
    Dexterity,
    Wittiness,
    Constitution,
    Mentality,
}

/// <summary>The datapack names of <see cref="BaseStat"/>: the attribute a skill's <c>basicProperty</c> names, which decides the resistance of its effects.</summary>
public static class BaseStatNames
{
    /// <summary>The datapack names, in the reference's order.</summary>
    public static readonly DatapackNames<BaseStat> Datapack = new(["STR", "INT", "DEX", "WIT", "CON", "MEN"]);
}

/// <summary>
/// The multiplier each value of a base attribute gives, from <c>stats/statBonus.xml</c>. Every value from 0 to 99 must have a row, because a value
/// outside the table has no multiplier at all.
/// </summary>
public sealed class BaseStatBonus
{
    /// <summary>The number of values the table covers. The reference's arrays have the same size.</summary>
    public const int MaxStatValue = 100;

    private readonly double[][] _bonusByStat;

    private BaseStatBonus(double[][] bonusByStat) => _bonusByStat = bonusByStat;

    /// <summary>The multiplier of <paramref name="value"/> in <paramref name="stat"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is outside 0 to 99.</exception>
    public double Get(BaseStat stat, int value)
    {
        if (value < 0 || value >= MaxStatValue)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"A base attribute is 0 to {MaxStatValue - 1}; the table has no row for {value}.");
        }

        return _bonusByStat[(int)stat][value];
    }

    /// <exception cref="InvalidDataException">A block is missing, a value is repeated or out of range, or a value has no row.</exception>
    public static BaseStatBonus Load(string path)
    {
        var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var bonusByStat = new double[Enum.GetValues<BaseStat>().Length][];
        foreach (var stat in Enum.GetValues<BaseStat>())
        {
            bonusByStat[(int)stat] = ReadBlock(root, Block(stat), path);
        }

        return new BaseStatBonus(bonusByStat);
    }

    private static double[] ReadBlock(XElement root, string block, string path)
    {
        var element = root.Element(block) ?? throw new InvalidDataException($"{path} has no {block} block.");
        var table = new double[MaxStatValue];
        var seen = new bool[MaxStatValue];
        foreach (var row in element.Elements("stat"))
        {
            var value = XmlConvert.ToInt32(RequiredAttribute(row, "value", path));
            if (value < 0 || value >= MaxStatValue || seen[value])
            {
                throw new InvalidDataException($"{path}: {block} has a value {value} that is out of range or repeated.");
            }

            seen[value] = true;
            table[value] = XmlConvert.ToDouble(RequiredAttribute(row, "bonus", path));
        }

        for (var value = 0; value < MaxStatValue; value++)
        {
            if (!seen[value])
            {
                throw new InvalidDataException($"{path}: {block} has no row for value {value}.");
            }
        }

        return table;
    }

    private static string Block(BaseStat stat) => stat switch
    {
        BaseStat.Strength => "STR",
        BaseStat.Intelligence => "INT",
        BaseStat.Dexterity => "DEX",
        BaseStat.Wittiness => "WIT",
        BaseStat.Constitution => "CON",
        BaseStat.Mentality => "MEN",
        _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, null),
    };

    private static string RequiredAttribute(XElement row, string name, string path) =>
        row.Attribute(name)?.Value ?? throw new InvalidDataException($"{path}: a stat row has no {name} attribute.");
}
