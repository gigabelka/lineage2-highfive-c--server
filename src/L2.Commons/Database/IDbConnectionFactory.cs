using MySqlConnector;
using L2.Commons.Config;

namespace L2.Commons.Database;

/// <summary>Opens pooled connections to the server database.</summary>
public interface IDbConnectionFactory
{
    /// <summary>Opens a connection. The caller disposes it to return it to the pool.</summary>
    ValueTask<MySqlConnection> OpenAsync(CancellationToken cancellationToken = default);
}

/// <summary>MySqlConnector-backed factory. The data source owns the connection pool.</summary>
public sealed class MySqlDbConnectionFactory : IDbConnectionFactory, IAsyncDisposable
{
    private readonly MySqlDataSource _dataSource;

    public MySqlDbConnectionFactory(DatabaseSettings settings)
    {
        _dataSource = new MySqlDataSource(settings.ToConnectionStringBuilder().ConnectionString);
    }

    public ValueTask<MySqlConnection> OpenAsync(CancellationToken cancellationToken = default) =>
        _dataSource.OpenConnectionAsync(cancellationToken);

    public ValueTask DisposeAsync() => _dataSource.DisposeAsync();
}
