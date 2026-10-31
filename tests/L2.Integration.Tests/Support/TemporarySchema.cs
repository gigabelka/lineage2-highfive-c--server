using MySqlConnector;
using L2.Commons.Config;
using L2.Tools.DbInstaller.Install;

namespace L2.Integration.Tests.Support;

/// <summary>
/// A throwaway database with a unique name. It is dropped when disposed, even when the test fails.
/// </summary>
internal sealed class TemporarySchema : IAsyncDisposable
{
    private TemporarySchema(string name)
    {
        Name = name;
        Settings = TestServer.SettingsFor(name);
    }

    public string Name { get; }

    public DatabaseSettings Settings { get; }

    /// <summary>An empty database.</summary>
    public static async Task<TemporarySchema> CreateEmptyAsync()
    {
        var schema = new TemporarySchema("l2test_" + Guid.NewGuid().ToString("N")[..12]);
        await using var server = await OpenServerAsync();
        await ExecuteAsync(server, $"CREATE DATABASE `{schema.Name}` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        return schema;
    }

    /// <summary>A database with the shipped schema installed in fresh mode.</summary>
    public static async Task<TemporarySchema> CreateInstalledAsync()
    {
        var schema = await CreateEmptyAsync();
        await SchemaInstallerFixture.InstallAsync(schema.Settings, SchemaMode.Fresh);
        return schema;
    }

    public async Task<MySqlConnection> OpenAsync()
    {
        var connection = new MySqlConnection(Settings.ToConnectionStringBuilder().ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    /// <summary>Runs setup SQL against this schema.</summary>
    public async Task ExecuteAsync(string sql)
    {
        await using var connection = await OpenAsync();
        await TemporarySchema.ExecuteAsync(connection, sql);
    }

    /// <summary>Returns one scalar value from this schema.</summary>
    public async Task<long> ScalarAsync(string sql)
    {
        await using var connection = await OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    public async ValueTask DisposeAsync()
    {
        await using var server = await OpenServerAsync();
        await ExecuteAsync(server, $"DROP DATABASE IF EXISTS `{Name}`");
    }

    internal static async Task<MySqlConnection> OpenServerAsync()
    {
        var connection = new MySqlConnection(TestServer.SettingsFor(string.Empty).ToConnectionStringBuilder(string.Empty).ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static async Task ExecuteAsync(MySqlConnection connection, string sql)
    {
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

/// <summary>Runs the real installer against a test schema.</summary>
internal static class SchemaInstallerFixture
{
    public static async Task<InstallSummary> InstallAsync(DatabaseSettings settings, SchemaMode mode)
    {
        var options = new InstallOptions(settings.Database, ShippedSchema.Directory, mode, Recreate: false, Confirmed: false);
        return await new SchemaInstaller(TextWriter.Null).InstallAsync(options, settings);
    }
}
