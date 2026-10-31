#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/SkillData.java, NpcData.java and ItemData.java (processDirectory: the XML files at the top of a datapack directory, then those of its custom subdirectory when the custom flag is on, with a custom definition replacing the base one that has the same key) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Data;

/// <summary>The files that a datapack loader reads, and the overlay the reference applies to them.</summary>
public static class DatapackFiles
{
    private const string CustomDirectory = "custom";

    /// <summary>The XML files at the top of a directory, in name order. The reference reads no deeper than this for a base directory.</summary>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    public static IReadOnlyList<string> Top(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The datapack directory {directory} does not exist.");
        }

        return Directory.EnumerateFiles(directory, "*.xml").Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>The XML files of the custom subdirectory of <paramref name="directory"/>, in name order. None when the subdirectory is absent.</summary>
    public static IReadOnlyList<string> Custom(string directory, bool recursive)
    {
        var custom = Path.Combine(directory, CustomDirectory);
        if (!Directory.Exists(custom))
        {
            return [];
        }

        var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        return Directory.EnumerateFiles(custom, "*.xml", option).Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Reads the base files and then the custom ones into one map. A key that two base files define is refused. A custom definition replaces the base
    /// one with the same key, and a key that two custom files define is refused.
    /// </summary>
    /// <param name="baseFiles">The base files, in the order they are read.</param>
    /// <param name="customFiles">The custom files, which are read after the base ones.</param>
    /// <param name="read">Reads the entries of one file.</param>
    /// <param name="what">What the entries are, for the message that names a repeated key.</param>
    /// <exception cref="InvalidDataException">A key is defined twice in the base files, or twice in the custom files.</exception>
    public static Dictionary<TKey, TValue> Overlay<TKey, TValue>(
        IReadOnlyList<string> baseFiles,
        IReadOnlyList<string> customFiles,
        Func<string, IEnumerable<KeyValuePair<TKey, TValue>>> read,
        string what)
        where TKey : notnull
    {
        var entries = new Dictionary<TKey, TValue>();
        foreach (var file in baseFiles)
        {
            foreach (var (key, value) in read(file))
            {
                if (!entries.TryAdd(key, value))
                {
                    throw new InvalidDataException($"{file}: {what} {key} is defined twice.");
                }
            }
        }

        var customKeys = new HashSet<TKey>();
        foreach (var file in customFiles)
        {
            foreach (var (key, value) in read(file))
            {
                if (!customKeys.Add(key))
                {
                    throw new InvalidDataException($"{file}: {what} {key} is defined twice among the custom files.");
                }

                entries[key] = value;
            }
        }

        return entries;
    }
}
