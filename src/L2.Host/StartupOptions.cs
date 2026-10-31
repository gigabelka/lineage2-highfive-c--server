namespace L2.Host;

/// <summary>Which half of the server a process runs.</summary>
public enum ServerRole
{
    /// <summary>The login server only. Reads the <c>[Login]</c> sections.</summary>
    Login,

    /// <summary>The game server only. Reads the <c>[Game]</c> sections.</summary>
    Game,

    /// <summary>Both halves in one process. Shared resources use the <c>[Game]</c> sections.</summary>
    Both,
}

/// <summary>Command-line options of the host.</summary>
/// <param name="Role">Halves to run.</param>
/// <param name="ConfigDirectory">Directory with the merged configuration files.</param>
/// <param name="RunFor">Stop after this long. Used by smoke tests; <c>null</c> runs until Ctrl+C.</param>
/// <param name="ShowHelp">The operator asked for the usage text; nothing else is started.</param>
public sealed record StartupOptions(ServerRole Role, string ConfigDirectory, TimeSpan? RunFor, bool ShowHelp = false)
{
    public const string Usage = """
        Usage: L2.Host [--role login|game|both] [--config-dir DIR] [--run-seconds N]

          --role          which halves to run (default: both)
          --config-dir    directory with the merged configuration (default: config)
          --run-seconds   stop after N seconds; for smoke tests (default: run until Ctrl+C)
        """;

    public static StartupOptions Parse(IReadOnlyList<string> args)
    {
        var role = ServerRole.Both;
        var configDirectory = "config";
        TimeSpan? runFor = null;

        for (var index = 0; index < args.Count; index++)
        {
            var option = args[index];
            switch (option)
            {
                case "--help" or "-h":
                    return new StartupOptions(role, configDirectory, runFor, ShowHelp: true);
                case "--role":
                    role = ParseRole(NextValue(args, ref index));
                    break;
                case "--config-dir":
                    configDirectory = NextValue(args, ref index);
                    break;
                case "--run-seconds":
                    runFor = TimeSpan.FromSeconds(ParseSeconds(NextValue(args, ref index)));
                    break;
                default:
                    throw new UsageException($"Unknown option '{option}'.\n\n{Usage}");
            }
        }

        return new StartupOptions(role, configDirectory, runFor);
    }

    private static string NextValue(IReadOnlyList<string> args, ref int index)
    {
        if (index + 1 >= args.Count)
        {
            throw new UsageException($"Option {args[index]} needs a value.\n\n{Usage}");
        }

        return args[++index];
    }

    private static ServerRole ParseRole(string value) => value switch
    {
        "login" => ServerRole.Login,
        "game" => ServerRole.Game,
        "both" => ServerRole.Both,
        _ => throw new UsageException($"Role '{value}' is not one of login, game, both."),
    };

    private static int ParseSeconds(string value) =>
        int.TryParse(value, out var seconds) && seconds > 0
            ? seconds
            : throw new UsageException($"--run-seconds needs a positive whole number, got '{value}'.");
}

/// <summary>A command-line mistake. The message is shown to the operator as is.</summary>
public sealed class UsageException(string message) : Exception(message);
