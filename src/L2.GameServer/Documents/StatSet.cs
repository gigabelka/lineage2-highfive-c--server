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
}
