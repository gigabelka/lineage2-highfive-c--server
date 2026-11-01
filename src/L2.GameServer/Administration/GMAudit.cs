#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/GMAudit.java (logAction: one file per game master, one line per command, and the
// sanitation of the name) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;

namespace L2.GameServer.Administration;

/// <summary>
/// The audit of the administrative commands: one line for each command a game master runs, in a file per game master under
/// <c>{LogDirectory}/GMAudit/</c>. The format is the reference's: <c>timestamp&gt;gm&gt;action&gt;target&gt;parameters</c>.
/// </summary>
/// <remarks>
/// The reference calls <c>GMAudit.logAction</c> from each command class and passes the character the command affects as the target. The port audits in
/// the dispatcher instead, so no command can forget it, and it does not know which character a command line names: the target is empty and the whole
/// command line is written as the parameters. The difference is recorded in <c>docs/hardening.md</c>.
/// </remarks>
public sealed class GMAudit
{
    private static readonly char[] IllegalCharacters =
    [
        '/', '\n', '\r', '\t', '\0', '\f', '`', '?', '*', '\\', '<', '>', '|', '"', ':',
    ];

    private static readonly object Gate = new();

    private readonly string _directory;

    /// <summary>Creates the audit directory, as the reference's static initialiser does.</summary>
    /// <param name="logDirectory">The configured log directory, under which <c>GMAudit/</c> is made.</param>
    public GMAudit(string logDirectory)
    {
        _directory = Path.Combine(logDirectory, "GMAudit");
        Directory.CreateDirectory(_directory);
    }

    /// <summary>The directory the audit files are written to.</summary>
    public string DirectoryPath => _directory;

    /// <summary>Writes one command of one game master.</summary>
    /// <param name="gameMaster">The name of the character that ran the command.</param>
    /// <param name="action">The command, such as <c>admin_spawn</c>.</param>
    /// <param name="target">The character or object the command affected, or an empty string when the dispatcher cannot tell.</param>
    /// <param name="parameters">The rest of the command line.</param>
    /// <returns>The file the line was written to, which a test reads.</returns>
    public string LogAction(string gameMaster, string action, string target = "", string parameters = "")
    {
        var timestamp = DateTimeOffset.Now.ToString("dd/MM/yyyy H:mm:ss", CultureInfo.InvariantCulture);
        var name = Sanitize(gameMaster);
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            name = "INVALID_GM_NAME_" + timestamp.Replace('/', '_').Replace(':', '_');
        }

        var path = Path.Combine(_directory, name + ".txt");
        lock (Gate)
        {
            File.AppendAllText(path, $"{timestamp}>{gameMaster}>{action}>{target}>{parameters}{Environment.NewLine}");
        }

        return path;
    }

    private static string Sanitize(string name)
    {
        var characters = name.ToCharArray();
        for (var index = 0; index < characters.Length; index++)
        {
            if (Array.IndexOf(IllegalCharacters, characters[index]) >= 0)
            {
                characters[index] = '_';
            }
        }

        return new string(characters);
    }
}
