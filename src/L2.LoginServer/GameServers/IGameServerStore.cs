namespace L2.LoginServer.GameServers;

/// <summary>One row of the <c>gameservers</c> table.</summary>
/// <param name="Id">The server id.</param>
/// <param name="HexId">The signed base-16 hex id, as stored.</param>
/// <param name="Host">The address the server registered with for <c>0.0.0.0</c>, or empty.</param>
public sealed record GameServerRow(int Id, string HexId, string Host);

/// <summary>The <c>gameservers</c> table. The MySQL implementation is <see cref="MySqlGameServerStore"/>.</summary>
public interface IGameServerStore
{
    Task<IReadOnlyList<GameServerRow>> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Stores a server that registered for the first time.</summary>
    Task InsertAsync(int id, string hexId, string host, CancellationToken cancellationToken);
}
