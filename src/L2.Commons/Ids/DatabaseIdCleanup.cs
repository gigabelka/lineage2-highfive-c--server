// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/managers/DatabaseIdManager.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Diagnostics;
using Dapper;
using MySqlConnector;
using Microsoft.Extensions.Logging;
using L2.Commons.Config;
using L2.Commons.Database;

namespace L2.Commons.Ids;

/// <summary>
/// The startup database pass that runs before ids are allocated: orphan cleanup, offline reset,
/// expiry of timers, and the scan of ids already in use.
/// </summary>
/// <remarks>
/// Cleanup statements that fail are logged and skipped, as in the reference server. The id scan
/// is different: if it fails, startup must fail, because allocating over ids of unknown use would
/// overwrite rows.
/// </remarks>
public sealed class DatabaseIdCleanup
{
    private readonly IDbConnectionFactory _connections;
    private readonly TimeProvider _time;
    private readonly ILogger<DatabaseIdCleanup> _logger;

    public DatabaseIdCleanup(IDbConnectionFactory connections, TimeProvider time, ILogger<DatabaseIdCleanup> logger)
    {
        _connections = connections;
        _time = time;
        _logger = logger;
    }

    public async Task CleanAsync(IdManagerConfig config, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var removed = 0;
        await using var connection = await _connections.OpenAsync(cancellationToken);

        if (config.DatabaseCleanUp)
        {
            foreach (var sql in IdCleanupQueries.Cleanup.Concat(IdCleanupQueries.Update))
            {
                removed += await TryExecuteAsync(connection, sql, parameters: null, cancellationToken);
            }

            _logger.LogInformation("Startup database cleanup removed {Rows} orphaned rows in {Elapsed}.", removed, stopwatch.Elapsed);
        }

        await TryExecuteAsync(connection, IdCleanupQueries.UpdateCharacterStatus, parameters: null, cancellationToken);

        var nowMilliseconds = _time.GetUtcNow().ToUnixTimeMilliseconds();
        foreach (var sql in IdCleanupQueries.Expiration)
        {
            await TryExecuteAsync(connection, sql, new { now = nowMilliseconds }, cancellationToken);
        }
    }

    /// <summary>Ids referenced by characters, items, clans, ground items and mail.</summary>
    /// <exception cref="MySqlException">A scan query failed. Startup must not continue.</exception>
    public async Task<IReadOnlyList<int>> ReadUsedIdsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await _connections.OpenAsync(cancellationToken);
        var ids = new List<int>();
        foreach (var sql in IdCleanupQueries.UsedIdScans)
        {
            ids.AddRange(await connection.QueryAsync<int>(new CommandDefinition(sql, cancellationToken: cancellationToken)));
        }

        return ids;
    }

    private async Task<int> TryExecuteAsync(MySqlConnection connection, string sql, object? parameters, CancellationToken cancellationToken)
    {
        try
        {
            return await connection.ExecuteAsync(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
        }
        catch (MySqlException exception)
        {
            _logger.LogWarning(exception, "Startup cleanup statement failed and was skipped: {Sql}", sql);
            return 0;
        }
    }
}
