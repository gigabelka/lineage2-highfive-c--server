#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/SecondaryAuthData.java (the second password switch, the attempts, the ban time,
// the recovery link and the forbidden passwords) (GPL, Copyright (c) 2013 L2jMobius; see PLAN.md, Licensing).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Security;

/// <summary>
/// The second password of the character selection, read from <c>config/SecondaryAuth.xml</c>. When it is enabled, a client must answer the second
/// password before it can select a character.
/// </summary>
/// <param name="Enabled">Whether the second password is asked at all.</param>
/// <param name="MaxAttempts">The number of wrong answers that bans the account. Zero bans on the first wrong answer, as the reference's comparison does.</param>
/// <param name="BanTime">How long the account is banned after the last wrong attempt.</param>
/// <param name="RecoveryLink">The link the client shows for a lost password.</param>
/// <param name="ForbiddenPasswords">The passwords the client refuses, because the shipped client checks that list itself.</param>
public sealed record SecondaryAuthConfig(
    bool Enabled,
    int MaxAttempts,
    TimeSpan BanTime,
    string RecoveryLink,
    IReadOnlySet<string> ForbiddenPasswords)
{
    /// <summary>The values of the shipped file when it is not read: the feature is off.</summary>
    public static SecondaryAuthConfig Disabled { get; } = new(false, 5, TimeSpan.FromMinutes(480), string.Empty, new HashSet<string>());

    /// <summary>Reads and validates <c>SecondaryAuth.xml</c>.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file does not match its schema, or a value is malformed.</exception>
    public static SecondaryAuthConfig Load(string configDirectory)
    {
        var document = DatapackXml.Load(Path.Combine(configDirectory, "SecondaryAuth.xml"));
        var list = document.Root ?? throw new InvalidDataException("SecondaryAuth.xml has no root element.");
        if (list.Name != "list")
        {
            throw new InvalidDataException($"SecondaryAuth.xml has the root <{list.Name}>; <list> was expected.");
        }

        var enabled = ReadBool(list, "enabled", false);
        var maxAttempts = ReadInt(list, "maxAttempts", 5);
        var banMinutes = ReadInt(list, "banTime", 480);
        var recoveryLink = list.Element("recoveryLink")?.Value.Trim() ?? string.Empty;
        var forbidden = list.Element("forbiddenPasswords")?.Elements("password").Select(element => element.Value.Trim()).ToHashSet(StringComparer.Ordinal)
            ?? new HashSet<string>(StringComparer.Ordinal);
        return new SecondaryAuthConfig(enabled, maxAttempts, TimeSpan.FromMinutes(banMinutes), recoveryLink, forbidden);
    }

    /// <summary>Whether a password is in the forbidden list.</summary>
    public bool IsForbiddenPassword(string password) => ForbiddenPasswords.Contains(password);

    private static bool ReadBool(XElement list, string name, bool defaultValue)
    {
        var text = list.Element(name)?.Value.Trim();
        return text is null ? defaultValue : bool.Parse(text);
    }

    private static int ReadInt(XElement list, string name, int defaultValue)
    {
        var text = list.Element(name)?.Value.Trim();
        return text is null ? defaultValue : int.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
    }
}
