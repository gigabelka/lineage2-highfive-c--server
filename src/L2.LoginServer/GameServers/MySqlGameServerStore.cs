// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/data/GameServerTable.java (registerServerOnDB and the table load) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using Dapper;
using L2.Commons.Database;

namespace L2.LoginServer.GameServers;

/// <summary>The <c>gameservers</c> table, with the statements the reference uses.</summary>
public sealed class MySqlGameServerStore(IDbConnectionFactory connections) : IGameServerStore
{
    // GameServerTable.java: the load of every row.
    private const string LoadSql = "SELECT server_id AS Id, hexid AS HexId, host AS Host FROM gameservers ORDER BY server_id";

    // GameServerTable.java:238, registerServerOnDB.
    private const string InsertSql = "INSERT INTO gameservers (hexid, server_id, host) VALUES (@hexId, @id, @host)";

    public async Task<IReadOnlyList<GameServerRow>> LoadAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<GameServerRow>(new CommandDefinition(LoadSql, cancellationToken: cancellationToken));
        return rows.ToArray();
    }

    public async Task InsertAsync(int id, string hexId, string host, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(InsertSql, new { id, hexId, host }, cancellationToken: cancellationToken));
    }
}
