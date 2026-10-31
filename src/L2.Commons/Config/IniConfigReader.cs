// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/util/ConfigReader.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using L2.Commons.Time;

namespace L2.Commons.Config;

/// <summary>
/// Reads the <c>Key = Value</c> files of the reference server.
/// </summary>
/// <remarks>
/// <para>
/// Differences from <c>java.util.Properties</c>, which the reference server uses:
/// keys and values are trimmed; there are no <c>\uXXXX</c> escapes, so Windows paths survive
/// unchanged; only <c>=</c> separates a key from its value.
/// </para>
/// <para>
/// Two additions for the merged configuration tree: <c>[Section]</c> headers, and an active
/// section. Keys above the first header are global. A key in the active section overrides the
/// global one, so <c>[Login]</c> and <c>[Game]</c> blocks can hold the values that differ between
/// the two halves.
/// </para>
/// <para>
/// Typed getters never throw. A missing key returns the default and is logged at Debug; a value
/// that does not parse returns the default and is logged at Warning. This is the reference
/// server's behaviour, with one change: a boolean that does not parse returns the default rather
/// than <c>false</c>.
/// </para>
/// </remarks>
public sealed class IniConfigReader
{
    private const string GlobalSection = "";

    private readonly Dictionary<string, Dictionary<string, string>> _sections = new(StringComparer.Ordinal);
    private readonly string? _activeSection;
    private readonly ILogger _logger;

    private IniConfigReader(string source, string? activeSection, ILogger logger)
    {
        Source = source;
        _activeSection = activeSection;
        _logger = logger;
        _sections[GlobalSection] = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    /// <summary>Human-readable origin of the values, used in log messages.</summary>
    public string Source { get; }

    /// <summary>
    /// Loads a file. A missing file is not an error: it is logged as a warning and every value
    /// then falls back to its default.
    /// </summary>
    public static IniConfigReader Load(string path, string? section = null, ILogger? logger = null)
    {
        var reader = new IniConfigReader(path, section, logger ?? NullLogger.Instance);
        if (!File.Exists(path))
        {
            reader._logger.LogWarning("Config file '{Path}' not found; every value falls back to its default.", path);
            return reader;
        }

        using var file = File.OpenText(path);
        reader.ParseFrom(file);
        return reader;
    }

    /// <summary>Parses configuration text. Used by tests and by tools that build configs in memory.</summary>
    public static IniConfigReader Parse(string text, string source = "<memory>", string? section = null, ILogger? logger = null)
    {
        var reader = new IniConfigReader(source, section, logger ?? NullLogger.Instance);
        using var lines = new StringReader(text);
        reader.ParseFrom(lines);
        return reader;
    }

    /// <summary>True when the key is present in the active section or in the global section.</summary>
    public bool Contains(string key) => TryGetRaw(key, out _);

    public bool GetBool(string key, bool defaultValue) => Get(key, defaultValue, bool.TryParse);

    public int GetInt(string key, int defaultValue) => Get(key, defaultValue, TryParseInt);

    public long GetLong(string key, long defaultValue) => Get(key, defaultValue, TryParseLong);

    public double GetDouble(string key, double defaultValue) => Get(key, defaultValue, TryParseDouble);

    public string GetString(string key, string defaultValue) => Get(key, defaultValue, TryParseString);

    public TEnum GetEnum<TEnum>(string key, TEnum defaultValue) where TEnum : struct, Enum =>
        Get(key, defaultValue, TryParseEnum<TEnum>);

    /// <summary>
    /// Splits the value on a literal delimiter. Blank entries are dropped, so an empty value
    /// yields an empty array.
    /// </summary>
    public int[] GetIntArray(string key, string delimiter, int[] defaultValue)
    {
        ArgumentException.ThrowIfNullOrEmpty(delimiter);
        return Get(key, defaultValue, (string raw, out int[] value) => TryParseIntArray(raw, delimiter, out value));
    }

    /// <summary>Parses a duration such as <c>30sec</c>, <c>5min</c> or <c>2hour</c>; see <see cref="DurationParser"/>.</summary>
    public TimeSpan GetDuration(string key, string defaultValue)
    {
        if (!DurationParser.TryParse(defaultValue, out var fallback))
        {
            throw new ArgumentException($"Default duration '{defaultValue}' is not a valid duration.", nameof(defaultValue));
        }

        return Get(key, fallback, DurationParser.TryParse);
    }

    private delegate bool ValueParser<T>(string raw, out T value);

    private T Get<T>(string key, T defaultValue, ValueParser<T> parse)
    {
        if (!TryGetRaw(key, out var raw))
        {
            _logger.LogDebug("Config '{Key}' not found in {Source}; using default {Default}.", key, Source, defaultValue);
            return defaultValue;
        }

        if (parse(raw, out var value))
        {
            return value;
        }

        _logger.LogWarning("Config '{Key}' in {Source} has invalid value '{Value}'; using default {Default}.", key, Source, raw, defaultValue);
        return defaultValue;
    }

    private bool TryGetRaw(string key, [NotNullWhen(true)] out string? value)
    {
        if (_activeSection is not null
            && _sections.TryGetValue(_activeSection, out var roleSection)
            && roleSection.TryGetValue(key, out value))
        {
            return true;
        }

        return _sections[GlobalSection].TryGetValue(key, out value);
    }

    private void ParseFrom(TextReader reader)
    {
        var current = _sections[GlobalSection];
        foreach (var (lineNumber, text) in LogicalLines(reader))
        {
            var line = text.Trim();
            if (line.Length == 0 || line[0] is '#' or '!')
            {
                continue;
            }

            if (line[0] == '[' && line[^1] == ']')
            {
                var name = line[1..^1].Trim();
                if (name.Length == 0)
                {
                    _logger.LogWarning("{Source}:{Line}: empty section name, line ignored.", Source, lineNumber);
                    continue;
                }

                if (!_sections.TryGetValue(name, out var section))
                {
                    section = new Dictionary<string, string>(StringComparer.Ordinal);
                    _sections[name] = section;
                }

                current = section;
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator < 0)
            {
                _logger.LogWarning("{Source}:{Line}: expected 'Key = Value', line ignored.", Source, lineNumber);
                continue;
            }

            var key = line[..separator].Trim();
            if (key.Length == 0)
            {
                _logger.LogWarning("{Source}:{Line}: empty key, line ignored.", Source, lineNumber);
                continue;
            }

            current[key] = line[(separator + 1)..].Trim();
        }
    }

    /// <summary>
    /// Joins physical lines that end with a backslash. Comment lines are never continued, which
    /// matches <c>Properties</c>. The reported line number is that of the first physical line.
    /// </summary>
    private static IEnumerable<(int LineNumber, string Text)> LogicalLines(TextReader reader)
    {
        var lineNumber = 0;
        string? physical;
        while ((physical = reader.ReadLine()) is not null)
        {
            var startLine = ++lineNumber;
            var text = physical;
            while (IsContinued(text) && (physical = reader.ReadLine()) is not null)
            {
                lineNumber++;
                text = text[..^1] + physical.TrimStart();
            }

            yield return (startLine, text);
        }
    }

    private static bool IsContinued(string text)
    {
        var trimmed = text.TrimStart();
        return trimmed.Length > 0 && trimmed[0] is not ('#' or '!') && text.EndsWith('\\');
    }

    private static bool TryParseInt(string raw, out int value) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

    private static bool TryParseLong(string raw, out long value) =>
        long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

    private static bool TryParseDouble(string raw, out double value) =>
        double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static bool TryParseString(string raw, out string value)
    {
        value = raw;
        return true;
    }

    private static bool TryParseEnum<TEnum>(string raw, out TEnum value) where TEnum : struct, Enum
    {
        if (Enum.GetNames<TEnum>().Contains(raw, StringComparer.Ordinal))
        {
            value = Enum.Parse<TEnum>(raw);
            return true;
        }

        value = default;
        return false;
    }

    private static bool TryParseIntArray(string raw, string delimiter, out int[] value)
    {
        var parts = raw.Split(delimiter, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var result = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!TryParseInt(parts[i], out result[i]))
            {
                value = [];
                return false;
            }
        }

        value = result;
        return true;
    }
}
