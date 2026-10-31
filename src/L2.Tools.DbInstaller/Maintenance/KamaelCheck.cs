using System.Globalization;
using MySqlConnector;

namespace L2.Tools.DbInstaller.Maintenance;

/// <summary>
/// Counts characters that still use a removed Kamael class id (123 to 136). The C# port has no
/// such classes, so the game server refuses to start while any remain (the start-up check is
/// wired in milestone M3a). The count is taken against the C# schema only.
/// </summary>
public static class KamaelCheck
{
    public const int FirstRemovedClassId = 123;
    public const int LastRemovedClassId = 136;

    /// <summary>Rows in <c>characters</c> whose class or base class is removed, and rows in <c>character_subclasses</c>.</summary>
    public sealed record Counts(long Characters, long Subclasses)
    {
        public long Total => Characters + Subclasses;
    }

    private const string CharacterSql =
        "SELECT COUNT(*) FROM characters WHERE (classid BETWEEN @first AND @last) OR (base_class BETWEEN @first AND @last)";

    private const string SubclassSql =
        "SELECT COUNT(*) FROM character_subclasses WHERE class_id BETWEEN @first AND @last";

    public static async Task<Counts> CountAsync(MySqlConnection connection, CancellationToken cancellationToken = default)
    {
        var characters = await CountAsync(connection, CharacterSql, cancellationToken);
        var subclasses = await CountAsync(connection, SubclassSql, cancellationToken);
        return new Counts(characters, subclasses);
    }

    private static async Task<long> CountAsync(MySqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@first", FirstRemovedClassId);
        command.Parameters.AddWithValue("@last", LastRemovedClassId);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }
}
