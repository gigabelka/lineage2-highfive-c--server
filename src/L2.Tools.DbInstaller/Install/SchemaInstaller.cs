using System.Globalization;
using System.Text.RegularExpressions;
using MySqlConnector;
using L2.Commons.Config;
using L2.Tools.DbInstaller.Sql;

namespace L2.Tools.DbInstaller.Install;

public enum SchemaMode
{
    /// <summary>Fresh for a missing or empty database, existing otherwise.</summary>
    Auto,

    /// <summary>Runs every statement. Refuses a database that already has tables.</summary>
    Fresh,

    /// <summary>
    /// Runs the <c>CREATE</c> statements only, and skips <c>DROP</c> and data seeds. Re-running them
    /// would destroy or duplicate rows of a live database.
    /// </summary>
    Existing,
}

/// <summary>Options of one <c>install</c> run.</summary>
public sealed record InstallOptions(
    string Database,
    string SqlDirectory,
    SchemaMode Mode,
    bool Recreate,
    bool Confirmed);

public sealed record InstallSummary(
    string Database,
    SchemaMode Mode,
    int Executed,
    int SkippedDrops,
    int SkippedData,
    int AlreadyPresent,
    int TablesAfterInstall,
    IReadOnlyList<string> MissingIndexes);

/// <summary>A request the installer refuses before touching the database.</summary>
public sealed class InstallRefusedException(string message) : Exception(message);

/// <summary>A statement failed. The database may be partly installed.</summary>
public sealed class InstallFailedException(string message, Exception inner) : Exception(message, inner);

/// <summary>
/// Installs the schema from <c>sql/login</c> and then <c>sql/game</c>, in file-name order, as the
/// reference installer does. It never writes to the reference database <c>l2jmobiush5</c>.
/// </summary>
public sealed partial class SchemaInstaller
{
    /// <summary>The reference server's database. It stays untouched so that it can serve as the oracle.</summary>
    public const string ReferenceDatabase = "l2jmobiush5";

    private const int TableAlreadyExists = 1050;
    private const int DuplicateKeyName = 1061;
    private static readonly string[] Folders = ["login", "game"];

    private readonly TextWriter _output;

    public SchemaInstaller(TextWriter output)
    {
        _output = output;
    }

    public async Task<InstallSummary> InstallAsync(InstallOptions options, DatabaseSettings settings, CancellationToken cancellationToken = default)
    {
        ValidateDatabaseName(options.Database);
        if (string.Equals(options.Database, ReferenceDatabase, StringComparison.OrdinalIgnoreCase))
        {
            throw new InstallRefusedException(
                $"Refusing to install into '{ReferenceDatabase}': it is the reference database and must stay unchanged. " +
                "Use a copy, e.g. l2jmobiush5_cs (see docs/database.md).");
        }

        if (!Directory.Exists(options.SqlDirectory))
        {
            throw new InstallRefusedException($"SQL directory '{options.SqlDirectory}' does not exist.");
        }

        await using var server = new MySqlConnection(settings.ToConnectionStringBuilder(databaseOverride: string.Empty).ConnectionString);
        await server.OpenAsync(cancellationToken);

        var exists = await DatabaseExistsAsync(server, options.Database, cancellationToken);
        var tables = exists ? await CountTablesAsync(server, options.Database, cancellationToken) : 0;

        if (options.Recreate)
        {
            if (!options.Confirmed)
            {
                throw new InstallRefusedException("--recreate drops the database and everything in it. Add --yes to confirm.");
            }

            if (exists)
            {
                await ExecuteAsync(server, $"DROP DATABASE `{options.Database}`", cancellationToken);
                _output.WriteLine($"Dropped database '{options.Database}'.");
            }

            exists = false;
            tables = 0;
        }

        var mode = ResolveMode(options, exists, tables);
        if (!exists)
        {
            await ExecuteAsync(
                server,
                $"CREATE DATABASE `{options.Database}` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci",
                cancellationToken);
            _output.WriteLine($"Created database '{options.Database}'.");
        }

        _output.WriteLine($"Installing into '{options.Database}' in {mode} mode.");

        await using var database = new MySqlConnection(settings.ToConnectionStringBuilder(options.Database).ConnectionString);
        await database.OpenAsync(cancellationToken);

        var counters = new Counters();
        foreach (var folder in Folders)
        {
            await InstallFolderAsync(database, Path.Combine(options.SqlDirectory, folder), folder, mode, counters, cancellationToken);
        }

        var tablesAfter = await CountTablesAsync(database, options.Database, cancellationToken);
        return new InstallSummary(
            options.Database,
            mode,
            counters.Executed,
            counters.SkippedDrops,
            counters.SkippedData,
            counters.AlreadyPresent,
            tablesAfter,
            counters.MissingIndexes);
    }

    private static SchemaMode ResolveMode(InstallOptions options, bool exists, int tables) => options.Mode switch
    {
        SchemaMode.Auto => tables == 0 ? SchemaMode.Fresh : SchemaMode.Existing,
        SchemaMode.Fresh when tables == 0 => SchemaMode.Fresh,
        SchemaMode.Fresh => throw new InstallRefusedException(
            $"Database '{options.Database}' already has {tables} tables. Use --mode existing, or --recreate --yes to start over."),
        SchemaMode.Existing when exists => SchemaMode.Existing,
        SchemaMode.Existing => throw new InstallRefusedException(
            $"Database '{options.Database}' does not exist. Use --mode fresh or --mode auto."),
        _ => throw new ArgumentOutOfRangeException(nameof(options), options.Mode, null),
    };

    private static async Task InstallFolderAsync(
        MySqlConnection database,
        string folder,
        string label,
        SchemaMode mode,
        Counters counters,
        CancellationToken cancellationToken)
    {
        if (!Directory.Exists(folder))
        {
            throw new InstallRefusedException($"Missing SQL folder '{folder}'.");
        }

        var files = Directory.GetFiles(folder, "*.sql")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        foreach (var file in files)
        {
            var statements = SqlStatementSplitter.Split(await File.ReadAllTextAsync(file, cancellationToken));
            var relative = $"{label}/{Path.GetFileName(file)}";
            for (var number = 1; number <= statements.Count; number++)
            {
                await RunStatementAsync(database, statements[number - 1], relative, number, mode, counters, cancellationToken);
            }
        }
    }

    private static async Task RunStatementAsync(
        MySqlConnection database,
        string statement,
        string location,
        int number,
        SchemaMode mode,
        Counters counters,
        CancellationToken cancellationToken)
    {
        var kind = SqlStatementClassifier.Classify(statement);
        if (mode == SchemaMode.Existing && kind == SqlStatementKind.Drop)
        {
            counters.SkippedDrops++;
            return;
        }

        if (mode == SchemaMode.Existing && kind == SqlStatementKind.Data)
        {
            counters.SkippedData++;
            return;
        }

        // Existing mode changes nothing but missing tables. A declared index that is absent is reported,
        // not created: the reference database predates some of them, and adding one is an operator decision.
        if (mode == SchemaMode.Existing && SqlStatementClassifier.TryParseIndex(statement, out var table, out var index))
        {
            if (await IndexExistsAsync(database, table, index, cancellationToken))
            {
                counters.AlreadyPresent++;
            }
            else
            {
                counters.MissingIndexes.Add($"{table}.{index} ({location})");
            }

            return;
        }

        try
        {
            await ExecuteAsync(database, statement, cancellationToken);
            counters.Executed++;
        }
        catch (MySqlException exception) when (mode == SchemaMode.Existing && IsAlreadyPresent(exception))
        {
            counters.AlreadyPresent++;
        }
        catch (MySqlException exception)
        {
            throw new InstallFailedException($"{location}, statement {number} failed: {exception.Message}", exception);
        }
    }

    private static bool IsAlreadyPresent(MySqlException exception) =>
        exception.Number is TableAlreadyExists or DuplicateKeyName;

    private static async Task ExecuteAsync(MySqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(sql, connection) { CommandTimeout = 600 };
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<bool> IndexExistsAsync(MySqlConnection connection, string table, string index, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema = DATABASE() AND table_name = @table AND index_name = @index",
            connection);
        command.Parameters.AddWithValue("@table", table);
        command.Parameters.AddWithValue("@index", index);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }

    private static async Task<bool> DatabaseExistsAsync(MySqlConnection server, string database, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME = @name",
            server);
        command.Parameters.AddWithValue("@name", database);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }

    private static async Task<int> CountTablesAsync(MySqlConnection connection, string database, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = @name AND table_type = 'BASE TABLE'",
            connection);
        command.Parameters.AddWithValue("@name", database);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    private static void ValidateDatabaseName(string database)
    {
        if (!DatabaseNamePattern().IsMatch(database))
        {
            throw new InstallRefusedException($"Database name '{database}' may contain only letters, digits, '_' and '$'.");
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9_$]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex DatabaseNamePattern();

    private sealed class Counters
    {
        public int Executed;
        public int SkippedDrops;
        public int SkippedData;
        public int AlreadyPresent;
        public List<string> MissingIndexes { get; } = [];
    }
}
