using L2.Tools.DbInstaller.Install;

namespace L2.Tools.DbInstaller;

/// <summary>A command-line mistake. The message is shown to the operator as is.</summary>
public sealed class UsageException(string message) : Exception(message);

/// <summary>Parsed arguments of the installer.</summary>
public sealed record CommandLine(
    string Command,
    string ConfigDirectory,
    string? Host,
    int? Port,
    string? User,
    string? Password,
    string? Database,
    string SqlDirectory,
    SchemaMode Mode,
    bool Recreate,
    bool Confirmed)
{
    public const string Usage = """
        Usage:
          L2.Tools.DbInstaller install [options]       install the schema
          L2.Tools.DbInstaller check-kamael [options]  count characters on removed Kamael classes
          L2.Tools.DbInstaller help

        Options (defaults come from config/Database.ini):
          --config-dir DIR     directory with Database.ini            (default: config)
          --host HOST          database host
          --port PORT          database port
          --user NAME          database user
          --password TEXT      database password
          --database NAME      target database   (default: Database from Database.ini)
          --sql-dir DIR        schema directory with login/ and game/ (default: sql)
          --mode MODE          auto | fresh | existing                (default: auto)
          --recreate           drop the database first; needs --yes
          --yes                confirm a destructive option

        Exit codes: 0 success, 1 database or SQL error, 2 usage or refusal, 3 Kamael characters found.
        """;

    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
        {
            return Create("help");
        }

        var command = args[0];
        if (command is "help" or "--help" or "-h")
        {
            return Create("help");
        }

        if (command is not ("install" or "check-kamael"))
        {
            throw new UsageException($"Unknown command '{command}'.\n\n{Usage}");
        }

        string? configDirectory = null, host = null, user = null, password = null, database = null, sqlDirectory = null, mode = null;
        int? port = null;
        var recreate = false;
        var confirmed = false;

        for (var index = 1; index < args.Count; index++)
        {
            var option = args[index];
            switch (option)
            {
                case "--recreate":
                    recreate = true;
                    break;
                case "--yes":
                    confirmed = true;
                    break;
                case "--config-dir" or "--host" or "--port" or "--user" or "--password" or "--database" or "--sql-dir" or "--mode":
                    if (index + 1 >= args.Count)
                    {
                        throw new UsageException($"Option {option} needs a value.");
                    }

                    var value = args[++index];
                    switch (option)
                    {
                        case "--config-dir": configDirectory = value; break;
                        case "--host": host = value; break;
                        case "--port": port = ParsePort(value); break;
                        case "--user": user = value; break;
                        case "--password": password = value; break;
                        case "--database": database = value; break;
                        case "--sql-dir": sqlDirectory = value; break;
                        case "--mode": mode = value; break;
                    }

                    break;
                default:
                    throw new UsageException($"Unknown option '{option}'.\n\n{Usage}");
            }
        }

        return new CommandLine(
            command,
            configDirectory ?? "config",
            host,
            port,
            user,
            password,
            database,
            sqlDirectory ?? "sql",
            ParseMode(mode),
            recreate,
            confirmed);
    }

    private static CommandLine Create(string command) =>
        new(command, "config", null, null, null, null, null, "sql", SchemaMode.Auto, false, false);

    private static int ParsePort(string value) =>
        int.TryParse(value, out var port) && port is > 0 and <= 65535
            ? port
            : throw new UsageException($"Port '{value}' is not a valid TCP port.");

    private static SchemaMode ParseMode(string? value) => value switch
    {
        null or "auto" => SchemaMode.Auto,
        "fresh" => SchemaMode.Fresh,
        "existing" => SchemaMode.Existing,
        _ => throw new UsageException($"Mode '{value}' is not one of auto, fresh, existing."),
    };
}
