// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/config/DatabaseConfig.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using MySqlConnector;

namespace L2.Commons.Config;

/// <summary>
/// Settings from <c>Database.ini</c>. Login and game share one database in this port; the
/// reference server's JDBC URL and the <c>Backup*</c> keys have no equivalent here.
/// </summary>
public sealed record DatabaseSettings(
    string Host,
    int Port,
    string Database,
    string Login,
    string Password,
    int MaximumPoolSize,
    int MinimumPoolSize,
    bool TestConnections)
{
    public const int MinimumPool = 4;
    public const int MaximumPool = 1000;

    public static DatabaseSettings From(IniConfigReader ini)
    {
        var maximum = Math.Clamp(ini.GetInt("MaxPoolSize", 100), MinimumPool, MaximumPool);
        return new DatabaseSettings(
            Host: ini.GetString("Host", "localhost"),
            Port: ini.GetInt("Port", 3306),
            Database: ini.GetString("Database", "l2jmobiush5_cs"),
            Login: ini.GetString("Login", "root"),
            Password: ini.GetString("Password", string.Empty),
            MaximumPoolSize: maximum,
            MinimumPoolSize: Math.Max(maximum / 10, 2),
            TestConnections: ini.GetBool("TestDatabaseConnections", false));
    }

    /// <summary>
    /// Builds the connection string. Connections are pooled by the string, so every caller that
    /// wants the same pool must use this method.
    /// </summary>
    /// <param name="databaseOverride">Connect to this database instead of the configured one, e.g. to create it.</param>
    public MySqlConnectionStringBuilder ToConnectionStringBuilder(string? databaseOverride = null) => new()
    {
        Server = Host,
        Port = (uint)Port,
        Database = databaseOverride ?? Database,
        UserID = Login,
        Password = Password,
        MinimumPoolSize = (uint)MinimumPoolSize,
        MaximumPoolSize = (uint)MaximumPoolSize,
        ConnectionTimeout = 10,
        ConnectionIdleTimeout = 300,
        ConnectionLifeTime = 600,
        SslMode = MySqlSslMode.None,
        AllowPublicKeyRetrieval = true,
        CharacterSet = "utf8mb4",
        // Count rows that changed, not rows that matched. The start-up cleanup reports its work
        // from these counts, and a re-run of an UPDATE that changes nothing must report zero.
        UseAffectedRows = true,
    };
}
