#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/CharacterCreate.java (the name checks, in the reference's order), commons/util/StringUtil.java (isAlphaNumeric) and config/ServerConfig.java (the pattern, with its fallback) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Text.RegularExpressions;

namespace L2.GameServer.Characters;

/// <summary>
/// The name checks of character creation, in the reference's order: the length, the forbidden words, then the letters and digits and the name
/// pattern. The first check that fails gives the refusal. A <c>CnameTemplate</c> that is not a valid pattern falls back to <c>.*</c>, as the
/// reference does, and <see cref="UsesFallbackPattern"/> says so, so that the caller can warn.
/// </summary>
public sealed class CharacterNameRules
{
    /// <summary>The longest name a character can have, counted in UTF-16 units as the reference counts it.</summary>
    public const int MaxNameLength = 16;

    private readonly Regex _pattern;
    private readonly IReadOnlyList<string> _forbiddenNames;

    public CharacterNameRules(CharacterCreationConfig config)
    {
        _forbiddenNames = config.ForbiddenNames.Select(word => word.ToLowerInvariant()).ToList();
        try
        {
            _pattern = new Regex(FullMatch(config.NameTemplate));
        }
        catch (ArgumentException)
        {
            UsesFallbackPattern = true;
            _pattern = new Regex(FullMatch(".*"));
        }
    }

    /// <summary>True when <c>CnameTemplate</c> is not a valid pattern, so that <c>.*</c> is used instead.</summary>
    public bool UsesFallbackPattern { get; }

    /// <summary>The refusal the name gets, or null when it passes every check.</summary>
    public CharacterCreationRefusal? Check(string name)
    {
        if (name.Length == 0 || name.Length > MaxNameLength)
        {
            return CharacterCreationRefusal.NameTooLong;
        }

        var lower = name.ToLowerInvariant();
        foreach (var word in _forbiddenNames)
        {
            if (lower.Contains(word, StringComparison.Ordinal))
            {
                return CharacterCreationRefusal.IncorrectName;
            }
        }

        return name.All(char.IsLetterOrDigit) && _pattern.IsMatch(name) ? null : CharacterCreationRefusal.IncorrectName;
    }

    // Java's matches() needs the whole input to match, which the anchors give here.
    private static string FullMatch(string template) => $@"\A(?:{template})\z";
}
