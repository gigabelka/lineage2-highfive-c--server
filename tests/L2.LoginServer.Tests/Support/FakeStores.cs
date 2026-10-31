using L2.LoginServer.Accounts;
using L2.LoginServer.GameServers;

namespace L2.LoginServer.Tests.Support;

/// <summary>An account store in memory. It records what the login half writes, so tests can check it.</summary>
internal sealed class FakeAccountStore : IAccountStore
{
    public Dictionary<string, AccountRecord> Accounts { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, AddressRules> Rules { get; } = new(StringComparer.Ordinal);

    public List<string> Logins { get; } = [];

    public Task<AccountRecord?> FindAsync(string login, CancellationToken cancellationToken) =>
        Task.FromResult(Accounts.GetValueOrDefault(login));

    public Task<AccountRecord> CreateAsync(string login, string passwordHash, string address, CancellationToken cancellationToken)
    {
        var account = new AccountRecord(login, passwordHash, 0, 1);
        Accounts[login] = account;
        return Task.FromResult(account);
    }

    public Task<AddressRules> GetAddressRulesAsync(string login, CancellationToken cancellationToken) =>
        Task.FromResult(Rules.GetValueOrDefault(login) ?? new AddressRules([], []));

    public Task RecordLoginAsync(string login, string address, CancellationToken cancellationToken)
    {
        Logins.Add(login);
        return Task.CompletedTask;
    }

    public Task SetLastServerAsync(string login, int serverId, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SetAccessLevelAsync(string login, int accessLevel, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SetTemporaryBanAsync(string login, long untilMilliseconds, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<bool> ChangePasswordAsync(string login, string currentHash, string newHash, CancellationToken cancellationToken) =>
        Task.FromResult(true);

    public Task SetTracertAsync(string login, string address, IReadOnlyList<string> hops, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

/// <summary>The <c>gameservers</c> table in memory.</summary>
internal sealed class FakeGameServerStore(IReadOnlyList<GameServerRow> rows) : IGameServerStore
{
    public List<GameServerRow> Inserted { get; } = [];

    public Task<IReadOnlyList<GameServerRow>> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(rows);

    public Task InsertAsync(int id, string hexId, string host, CancellationToken cancellationToken)
    {
        Inserted.Add(new GameServerRow(id, hexId, host));
        return Task.CompletedTask;
    }
}
