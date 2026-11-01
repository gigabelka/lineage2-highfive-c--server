#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/AdminData.java (the two files of access levels and administrative commands, the
// lookup of a command's rights, the child chain of a level, and the refusal of a command that has no declared rights) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Administration;

/// <summary>
/// The access levels of <c>config/AccessLevels.xml</c> and the administrative commands of <c>config/AdminCommands.xml</c>, read once at start-up and again
/// when an administrator asks for them to be reloaded.
/// </summary>
/// <remarks>
/// The reference has 892 command names registered by its handlers against 469 declared rights, so an undeclared command falls through its lookup, which
/// grants it to the highest level. The port does not copy that: a command with no declared right is refused for every level, and
/// <c>AdminCommandBindingTests</c> keeps the file and the handler table in step in both directions, so the refusal is never reached in a correct build.
/// </remarks>
public sealed class AdminData
{
    private readonly string? _configDirectory;
    private readonly ILogger<AdminData>? _logger;
    private volatile Snapshot _snapshot;

    /// <summary>Builds the data from levels and rights that are already in memory. Tests use it; the host reads the two files.</summary>
    public AdminData(IEnumerable<AccessLevel> levels, IEnumerable<AdminCommandRight> rights)
    {
        _snapshot = Snapshot.Of(levels, rights);
    }

    private AdminData(string configDirectory, Snapshot snapshot, ILogger<AdminData>? logger)
    {
        _configDirectory = configDirectory;
        _logger = logger;
        _snapshot = snapshot;
        LogCounts(snapshot);
    }

    /// <summary>Every declared level, by its number.</summary>
    public IReadOnlyDictionary<int, AccessLevel> Levels => _snapshot.Levels;

    /// <summary>Every declared command, by its <c>admin_</c> name.</summary>
    public IReadOnlyDictionary<string, AdminCommandRight> Rights => _snapshot.Rights;

    /// <summary>The highest declared level, which is the master level.</summary>
    public AccessLevel MasterLevel => GetAccessLevel(_snapshot.HighestLevel);

    /// <summary>The directory that holds the two files, when the data was read from disk.</summary>
    public string? ConfigDirectory => _configDirectory;

    /// <summary>
    /// Reads <c>AccessLevels.xml</c> and then <c>AdminCommands.xml</c> from the configuration directory.
    /// </summary>
    /// <exception cref="FileNotFoundException">One of the files does not exist.</exception>
    /// <exception cref="InvalidDataException">A file is malformed, declares a level or command twice, or a command names a level that is not declared.</exception>
    public static AdminData Load(string configDirectory, ILogger<AdminData>? logger = null)
    {
        var snapshot = Read(configDirectory);
        return new AdminData(Path.GetFullPath(configDirectory), snapshot, logger);
    }

    /// <summary>Reads the two files again. The old data stays in place when a file cannot be read.</summary>
    /// <exception cref="InvalidOperationException">The data was not read from disk, so there is nothing to reload.</exception>
    public void Reload()
    {
        if (_configDirectory is null)
        {
            throw new InvalidOperationException("The access data was built in memory and has no files to reload.");
        }

        _snapshot = Read(_configDirectory);
        LogCounts(_snapshot);
    }

    /// <summary>The level of a character's <c>accesslevel</c> column. A level the file does not declare is read as an ordinary player's level.</summary>
    public AccessLevel GetAccessLevel(int level) => Resolve(_snapshot, level);

    /// <summary>Whether the file declares the level.</summary>
    public bool HasAccessLevel(int level) => _snapshot.Levels.ContainsKey(level);

    /// <summary>
    /// Whether a character of the given level may run the command. A command with no declared right is refused, and the command's level is reached by the
    /// character's level itself or through its child chain.
    /// </summary>
    public bool HasAccess(string command, AccessLevel playerLevel)
    {
        var snapshot = _snapshot;
        if (!snapshot.Rights.TryGetValue(command, out var right))
        {
            _logger?.LogInformation("AdminCommand: no rights are declared for '{Command}'; it is refused.", command);
            return false;
        }

        var required = Resolve(snapshot, right.AccessLevel);
        return required.Level == playerLevel.Level || HasChildAccess(playerLevel, required);
    }

    /// <summary>Whether a character of the given numeric level may run the command.</summary>
    public bool HasAccess(string command, int playerLevel) => HasAccess(command, GetAccessLevel(playerLevel));

    /// <summary>Whether the command asks the client for a confirmation before it runs. A command with no declared right asks for none.</summary>
    public bool RequireConfirm(string command) => _snapshot.Rights.TryGetValue(command, out var right) && right.RequireConfirm;

    /// <summary>
    /// Whether <paramref name="level"/> inherits the rights of <paramref name="candidate"/> through its chain of child levels. A level does not inherit its
    /// own rights through the chain; the caller checks the level itself first.
    /// </summary>
    public bool HasChildAccess(AccessLevel level, AccessLevel candidate) => HasChildAccess(level, candidate, []);

    private bool HasChildAccess(AccessLevel level, AccessLevel candidate, HashSet<int> seen)
    {
        if (level.ChildAccess <= 0 || !seen.Add(level.Level))
        {
            return false;
        }

        var child = GetAccessLevel(level.ChildAccess);
        return child.Level == candidate.Level || HasChildAccess(child, candidate, seen);
    }

    private static AccessLevel Resolve(Snapshot snapshot, int level)
    {
        if (snapshot.Levels.TryGetValue(level, out var declared))
        {
            return declared;
        }

        return level < 0 ? AccessLevel.Banned : AccessLevel.User;
    }

    private static Snapshot Read(string configDirectory)
    {
        var accessLevels = ReadLevels(Path.Combine(configDirectory, "AccessLevels.xml"));
        var rights = ReadRights(Path.Combine(configDirectory, "AdminCommands.xml"), accessLevels);
        return Snapshot.Of(accessLevels, rights);
    }

    private static List<AccessLevel> ReadLevels(string path)
    {
        var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var levels = new List<AccessLevel>();
        var seen = new HashSet<int>();
        foreach (var element in root.Elements("access"))
        {
            var level = new AccessLevel(
                element.IntAttribute("level"),
                element.StringAttribute("name", "User"),
                Color(element, "nameColor"),
                Color(element, "titleColor"),
                element.IntAttribute("childAccess", 0),
                element.BoolAttribute("isGM", false),
                element.BoolAttribute("allowPeaceAttack", false),
                element.BoolAttribute("allowFixedRes", false),
                element.BoolAttribute("allowTransaction", true),
                element.BoolAttribute("allowAltg", false),
                element.BoolAttribute("giveDamage", true),
                element.BoolAttribute("takeAggro", true),
                element.BoolAttribute("gainExp", true));
            if (!seen.Add(level.Level))
            {
                throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: access level {level.Level} is declared twice in {path}.");
            }

            levels.Add(level);
        }

        if (levels.Count == 0)
        {
            throw new InvalidDataException($"{path} declares no access level.");
        }

        foreach (var level in levels.Where(level => level.ChildAccess != 0 && !seen.Contains(level.ChildAccess)))
        {
            throw new InvalidDataException($"{path}: level {level.Level} inherits level {level.ChildAccess}, which is not declared.");
        }

        return levels;
    }

    private static List<AdminCommandRight> ReadRights(string path, IReadOnlyList<AccessLevel> levels)
    {
        var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var declaredLevels = levels.Select(level => level.Level).ToHashSet();
        var rights = new List<AdminCommandRight>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var element in root.Elements("admin"))
        {
            var command = "admin_" + element.StringAttribute("command");
            var right = new AdminCommandRight(
                command,
                element.StringAttribute("description", string.Empty),
                element.IntAttribute("accessLevel", 100),
                element.BoolAttribute("confirmDlg", false));
            if (!seen.Add(command))
            {
                throw new InvalidDataException($"{path}: the command {command} is declared twice.");
            }

            if (!declaredLevels.Contains(right.AccessLevel))
            {
                throw new InvalidDataException($"{path}: {command} needs access level {right.AccessLevel}, which AccessLevels.xml does not declare.");
            }

            rights.Add(right);
        }

        return rights;
    }

    private static int Color(XElement element, string attribute)
    {
        var text = element.StringAttribute(attribute, "FFFFFF").Trim();
        if (text.StartsWith('#'))
        {
            text = text[1..];
        }

        try
        {
            return Convert.ToInt32(text, 16);
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: the colour {attribute} is not hexadecimal.", exception);
        }
        catch (OverflowException exception)
        {
            throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: the colour {attribute} is longer than 24 bits.", exception);
        }
    }

    private void LogCounts(Snapshot snapshot) =>
        _logger?.LogInformation(
            "AdminData: loaded {Levels} access levels and {Commands} access commands.",
            snapshot.Levels.Count,
            snapshot.Rights.Count);

    private sealed record Snapshot(
        IReadOnlyDictionary<int, AccessLevel> Levels,
        IReadOnlyDictionary<string, AdminCommandRight> Rights,
        int HighestLevel)
    {
        public static Snapshot Of(IEnumerable<AccessLevel> levels, IEnumerable<AdminCommandRight> rights)
        {
            var byLevel = new Dictionary<int, AccessLevel>();
            foreach (var level in levels)
            {
                if (!byLevel.TryAdd(level.Level, level))
                {
                    throw new InvalidDataException($"Access level {level.Level} is declared twice.");
                }
            }

            var byCommand = new Dictionary<string, AdminCommandRight>(StringComparer.OrdinalIgnoreCase);
            foreach (var right in rights)
            {
                if (!byCommand.TryAdd(right.Command, right))
                {
                    throw new InvalidDataException($"The command {right.Command} is declared twice.");
                }
            }

            if (byLevel.Count == 0)
            {
                throw new InvalidDataException("No access level is declared.");
            }

            return new Snapshot(byLevel, byCommand, byLevel.Keys.Max());
        }
    }
}
