using MySqlConnector;
using L2.Commons.Config;

namespace L2.Integration.Tests.Support;

/// <summary>
/// The MySQL/MariaDB server for database tests, named by the <c>L2_TEST_MYSQL</c> environment
/// variable. The value is a connection string without a database, for example
/// <c>Server=127.0.0.1;Port=3306;User ID=root;Password=</c>. Tests create and drop their own schemas.
/// </summary>
internal static class TestServer
{
    public const string Variable = "L2_TEST_MYSQL";

    public const string SkipReason = "Set L2_TEST_MYSQL to a server connection string (without a database) to run database tests.";

    public static bool IsConfigured => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable));

    public static MySqlConnectionStringBuilder ServerBuilder() =>
        new(Environment.GetEnvironmentVariable(Variable) ?? throw new InvalidOperationException($"{Variable} is not set."));

    public static DatabaseSettings SettingsFor(string database)
    {
        var builder = ServerBuilder();
        return new DatabaseSettings(
            Host: builder.Server,
            Port: (int)builder.Port,
            Database: database,
            Login: builder.UserID,
            Password: builder.Password,
            MaximumPoolSize: 10,
            MinimumPoolSize: 2,
            TestConnections: false);
    }
}
