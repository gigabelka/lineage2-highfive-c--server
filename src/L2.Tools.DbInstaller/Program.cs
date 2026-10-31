using MySqlConnector;
using L2.Commons.Config;
using L2.Tools.DbInstaller.Install;
using L2.Tools.DbInstaller.Maintenance;

namespace L2.Tools.DbInstaller;

internal static class Program
{
    private const int ExitOk = 0;
    private const int ExitFailed = 1;
    private const int ExitUsage = 2;
    private const int ExitKamaelFound = 3;

    public static async Task<int> Main(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };

        try
        {
            var commandLine = CommandLine.Parse(args);
            if (commandLine.Command == "help")
            {
                Console.WriteLine(CommandLine.Usage);
                return ExitOk;
            }

            var settings = ResolveSettings(commandLine);
            return commandLine.Command switch
            {
                "install" => await InstallAsync(commandLine, settings, cancellation.Token),
                _ => await CheckKamaelAsync(commandLine, settings, cancellation.Token),
            };
        }
        catch (UsageException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return ExitUsage;
        }
        catch (InstallRefusedException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return ExitUsage;
        }
        catch (InstallFailedException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return ExitFailed;
        }
        catch (MySqlException exception)
        {
            Console.Error.WriteLine($"Database error {exception.Number}: {exception.Message}");
            return ExitFailed;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Cancelled.");
            return ExitFailed;
        }
    }

    private static async Task<int> InstallAsync(CommandLine commandLine, DatabaseSettings settings, CancellationToken cancellationToken)
    {
        var options = new InstallOptions(
            settings.Database,
            Path.GetFullPath(commandLine.SqlDirectory),
            commandLine.Mode,
            commandLine.Recreate,
            commandLine.Confirmed);

        var summary = await new SchemaInstaller(Console.Out).InstallAsync(options, settings, cancellationToken);
        Console.WriteLine(
            $"Done. Database '{summary.Database}': executed {summary.Executed} statements, " +
            $"skipped {summary.SkippedDrops} DROP and {summary.SkippedData} data statements, " +
            $"{summary.AlreadyPresent} objects already present. Tables now: {summary.TablesAfterInstall}.");
        if (summary.MissingIndexes.Count > 0)
        {
            Console.WriteLine($"Warning: {summary.MissingIndexes.Count} declared indexes are missing and were NOT created in {summary.Mode} mode:");
            foreach (var index in summary.MissingIndexes)
            {
                Console.WriteLine($"  {index}");
            }
        }

        return ExitOk;
    }

    private static async Task<int> CheckKamaelAsync(CommandLine commandLine, DatabaseSettings settings, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(settings.ToConnectionStringBuilder().ConnectionString);
        await connection.OpenAsync(cancellationToken);

        var counts = await KamaelCheck.CountAsync(connection, cancellationToken);
        Console.WriteLine($"Database '{settings.Database}': {counts.Characters} characters and {counts.Subclasses} subclass rows use a removed Kamael class (ids {KamaelCheck.FirstRemovedClassId}-{KamaelCheck.LastRemovedClassId}).");
        if (counts.Total == 0)
        {
            return ExitOk;
        }

        Console.Error.WriteLine("Run sql/maintenance/kamael-remove-characters.sql against the C# copy before starting the game server.");
        return ExitKamaelFound;
    }

    /// <summary>Database.ini supplies the defaults; command-line options override them one by one.</summary>
    private static DatabaseSettings ResolveSettings(CommandLine commandLine)
    {
        var ini = IniConfigReader.Load(Path.Combine(commandLine.ConfigDirectory, "Database.ini"));
        var configured = DatabaseSettings.From(ini);
        return configured with
        {
            Host = commandLine.Host ?? configured.Host,
            Port = commandLine.Port ?? configured.Port,
            Login = commandLine.User ?? configured.Login,
            Password = commandLine.Password ?? configured.Password,
            Database = commandLine.Database ?? configured.Database,
        };
    }
}
