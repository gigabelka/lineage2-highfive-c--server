#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/StatSet.java (the named values that an element leaves behind) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;

namespace L2.GameServer.Documents;

/// <summary>
/// The named values of one datapack element: a skill level's set, an effect's attributes, an effect's parameters. The reference keeps typed objects.
/// The port keeps the text the datapack holds, and a reader that needs a number parses it where it reads, so a value that is not a number fails
/// at that reader.
/// </summary>
public sealed class StatSet
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    /// <summary>The number of values set.</summary>
    public int Count => _values.Count;

    /// <summary>The names of the values set, in no particular order.</summary>
    public IEnumerable<string> Names => _values.Keys;

    /// <summary>Sets a value, replacing the one already under the name.</summary>
    public void Set(string name, string value) => _values[name] = value;

    /// <summary>Whether a value is set under the name.</summary>
    public bool Contains(string name) => _values.ContainsKey(name);

    /// <summary>The text of the value under the name, or null when none is set.</summary>
    public string? Get(string name) => _values.GetValueOrDefault(name);

    /// <summary>The text of the value under the name.</summary>
    /// <exception cref="KeyNotFoundException">No value is set under the name.</exception>
    public string GetString(string name) =>
        _values.TryGetValue(name, out var value) ? value : throw new KeyNotFoundException($"No value is set under the name {name}.");

    /// <summary>The value under the name read as a decimal integer.</summary>
    /// <exception cref="KeyNotFoundException">No value is set under the name.</exception>
    /// <exception cref="FormatException">The value is not an integer.</exception>
    public int GetInt(string name) => int.Parse(GetString(name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

    /// <summary>The value under the name read as an integer, or the default when none is set.</summary>
    /// <exception cref="FormatException">The value is not an integer.</exception>
    public int GetInt(string name, int defaultValue) => Contains(name) ? GetInt(name) : defaultValue;

    /// <summary>
    /// The value under the name read as a single-precision number, or the default when none is set. The reference reads its powers as <c>float</c>, so
    /// a power of 1.3 is 1.2999999523162842 in the formulas; a <c>double</c> here would change the damage by that rounding.
    /// </summary>
    /// <exception cref="FormatException">The value is not a number.</exception>
    public float GetFloat(string name, float defaultValue) =>
        Contains(name) ? float.Parse(GetString(name), NumberStyles.Float, CultureInfo.InvariantCulture) : defaultValue;

    /// <summary>The value under the name as a double, or the default when none is set. The reference reads an effect's power as a double.</summary>
    public double GetDouble(string name, double defaultValue) =>
        Contains(name) ? double.Parse(GetString(name), NumberStyles.Float, CultureInfo.InvariantCulture) : defaultValue;

    /// <summary>The value under the name read as true or false, or the default when none is set. The datapack writes <c>true</c> and <c>false</c>.</summary>
    public bool GetBool(string name, bool defaultValue) =>
        Contains(name) ? string.Equals(GetString(name), "true", StringComparison.OrdinalIgnoreCase) : defaultValue;

    /// <summary>
    /// The value under the name read as a member of an enum, or the default when none is set.
    /// </summary>
    /// <exception cref="InvalidDataException">The value is not a datapack name of the enum.</exception>
    public T GetEnum<T>(string name, DatapackNames<T> names, T defaultValue)
        where T : struct, Enum =>
        Contains(name) ? names.Parse(GetString(name)) : defaultValue;
}
