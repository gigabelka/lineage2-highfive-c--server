#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/ExperienceData.java (the table of the experience each level starts at) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// The experience each level starts at, from <c>stats/players/experience.xml</c>. A row's <c>tolevel</c> is the experience a character needs to
/// stand at that row's <c>level</c>. The table must hold every level from 1 to the highest level it names.
/// </summary>
public sealed class ExperienceTable
{
    private readonly long[] _expByLevel;

    private ExperienceTable(int maxLevel, long[] expByLevel)
    {
        MaxLevel = maxLevel;
        _expByLevel = expByLevel;
    }

    /// <summary>The highest level a character can reach, from the <c>maxLevel</c> attribute.</summary>
    public int MaxLevel { get; }

    /// <summary>
    /// The experience a character needs to stand at <paramref name="level"/>. A level below 1 needs none, and a level above the table takes the
    /// last row's value, so the progress of a character at the top of the table is computed against the same value.
    /// </summary>
    public long ExpForLevel(int level)
    {
        if (level < 1)
        {
            return 0;
        }

        return level < _expByLevel.Length ? _expByLevel[level] : _expByLevel[^1];
    }

    /// <summary>
    /// The share of the way to the next level that a character with <paramref name="exp"/> at <paramref name="level"/> has done. The reference
    /// computes it in single precision and widens the result, so the port does the same, and the client shows the same bar.
    /// </summary>
    public double ProgressOf(long exp, int level)
    {
        var floor = ExpForLevel(level);
        var ceiling = ExpForLevel(level + 1);
        return (float)(exp - floor) / (ceiling - floor);
    }

    /// <summary>Reads the table from <paramref name="path"/>.</summary>
    /// <exception cref="InvalidDataException">A row is missing, repeated or malformed.</exception>
    public static ExperienceTable Load(string path)
    {
        var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var maxLevel = XmlConvert.ToInt32(root.Attribute("maxLevel")?.Value ?? throw new InvalidDataException($"{path}: no maxLevel attribute."));

        var rows = root.Elements("experience")
            .Select(row => (Level: XmlConvert.ToInt32(RequiredAttribute(row, "level", path)), ToLevel: XmlConvert.ToInt64(RequiredAttribute(row, "tolevel", path))))
            .ToList();
        var expByLevel = new long[rows.Max(row => row.Level) + 1];
        var seen = new bool[expByLevel.Length];
        foreach (var (level, toLevel) in rows)
        {
            if (level < 1 || seen[level])
            {
                throw new InvalidDataException($"{path}: level {level} is repeated or below 1.");
            }

            seen[level] = true;
            expByLevel[level] = toLevel;
        }

        for (var level = 1; level <= maxLevel; level++)
        {
            if (level >= seen.Length || !seen[level])
            {
                throw new InvalidDataException($"{path}: level {level} has no row, but maxLevel is {maxLevel}.");
            }
        }

        return new ExperienceTable(maxLevel, expByLevel);
    }

    private static string RequiredAttribute(XElement row, string name, string path) =>
        row.Attribute(name)?.Value ?? throw new InvalidDataException($"{path}: a row has no {name} attribute.");
}
