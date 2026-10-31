#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/PlayerTemplateData.java (the lvlUpgainData block of each template) and entity/actor/templates/PlayerTemplate.java (the hp, mp and cp of each level) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// The maximum HP, MP and CP of a class at one level, before the bonus of the attribute that scales it. The reference stores them in single
/// precision, and so does the port, so a value is multiplied the same way.
/// </summary>
/// <param name="Hp">The maximum HP at the level, before the constitution multiplier.</param>
/// <param name="Mp">The maximum MP at the level, before the mentality multiplier.</param>
/// <param name="Cp">The maximum CP at the level, before the constitution multiplier.</param>
/// <param name="HpRegen">The HP regeneration at the level, before the level and constitution modifiers.</param>
/// <param name="MpRegen">The MP regeneration at the level, before the level and mentality modifiers.</param>
/// <param name="CpRegen">The CP regeneration at the level, before the level and constitution modifiers.</param>
public sealed record LevelUpGain(float Hp, float Mp, float Cp, float HpRegen = 0, float MpRegen = 0, float CpRegen = 0);

/// <summary>
/// The level-up table of each template in <c>stats/players/templates/**</c>, keyed by class id and then by level. The reference reads the same files
/// for the static block and for this table. The port reads only the table here; the static block is read by <see cref="PlayerTemplates"/>.
/// </summary>
public sealed class PlayerLevelUps
{
    private readonly Dictionary<int, LevelUpGain[]> _byClassId;

    private PlayerLevelUps(Dictionary<int, LevelUpGain[]> byClassId) => _byClassId = byClassId;

    /// <summary>The number of classes with a table.</summary>
    public int Count => _byClassId.Count;

    /// <summary>The gain of <paramref name="classId"/> at <paramref name="level"/>.</summary>
    /// <exception cref="KeyNotFoundException">The class has no table, or the table has no row for that level.</exception>
    public LevelUpGain Get(int classId, int level)
    {
        if (!_byClassId.TryGetValue(classId, out var gains) || level < 1 || level >= gains.Length)
        {
            throw new KeyNotFoundException($"Class {classId} has no level-up gain for level {level} in the datapack.");
        }

        return gains[level];
    }

    /// <summary>Reads every <c>.xml</c> file under <paramref name="directory"/>, in path order, so a load is repeatable.</summary>
    /// <exception cref="InvalidDataException">A file is malformed, a level is missing or repeated, or two files define the same class.</exception>
    public static PlayerLevelUps Load(string directory)
    {
        var byClassId = new Dictionary<int, LevelUpGain[]>();
        foreach (var path in Directory.EnumerateFiles(directory, "*.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
            var classId = XmlConvert.ToInt32(root.Element("classId")?.Value ?? throw new InvalidDataException($"{path}: no classId element."));
            if (byClassId.ContainsKey(classId))
            {
                throw new InvalidDataException($"{path}: class {classId} is already defined by another template.");
            }

            byClassId.Add(classId, ReadGains(root, path));
        }

        return new PlayerLevelUps(byClassId);
    }

    private static LevelUpGain[] ReadGains(XElement root, string path)
    {
        var block = root.Element("lvlUpgainData") ?? throw new InvalidDataException($"{path} has no lvlUpgainData block.");
        var rows = block.Elements("level")
            .Select(row => (Level: XmlConvert.ToInt32(RequiredAttribute(row, "val", path)), Gain: ReadGain(row, path)))
            .ToList();
        if (rows.Count == 0)
        {
            throw new InvalidDataException($"{path}: lvlUpgainData has no level rows.");
        }

        var gains = new LevelUpGain[rows.Max(row => row.Level) + 1];
        var seen = new bool[gains.Length];
        foreach (var (level, gain) in rows)
        {
            if (level < 1 || seen[level])
            {
                throw new InvalidDataException($"{path}: level {level} is repeated or below 1.");
            }

            seen[level] = true;
            gains[level] = gain;
        }

        for (var level = 1; level < gains.Length; level++)
        {
            if (!seen[level])
            {
                throw new InvalidDataException($"{path}: level {level} has no row; every level from 1 to {gains.Length - 1} is needed.");
            }
        }

        return gains;
    }

    private static LevelUpGain ReadGain(XElement row, string path) => new(
        Hp: ReadSingle(row, "hp", path),
        Mp: ReadSingle(row, "mp", path),
        Cp: ReadSingle(row, "cp", path),
        HpRegen: row.Element("hpRegen") is null ? 0 : ReadSingle(row, "hpRegen", path),
        MpRegen: row.Element("mpRegen") is null ? 0 : ReadSingle(row, "mpRegen", path),
        CpRegen: row.Element("cpRegen") is null ? 0 : ReadSingle(row, "cpRegen", path));

    // The reference parses a double and casts it to a float, so the cast is done in the same order here.
    private static float ReadSingle(XElement row, string name, string path)
    {
        var value = row.Element(name)?.Value ?? throw new InvalidDataException($"{path}: a level row has no {name} element.");
        return (float)XmlConvert.ToDouble(value);
    }

    private static string RequiredAttribute(XElement row, string name, string path) =>
        row.Attribute(name)?.Value ?? throw new InvalidDataException($"{path}: a level row has no {name} attribute.");
}
