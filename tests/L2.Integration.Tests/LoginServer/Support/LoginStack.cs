using System.Net;
using System.Threading;
using L2.Commons.Crypto;
using L2.Commons.Scheduling;
using L2.LoginServer.Accounts;
using L2.LoginServer.Clients;
using L2.LoginServer.Config;
using L2.LoginServer.GameServers;
using L2.LoginServer.Link;
using L2.LoginServer.Login;
using L2.LoginServer.Security;
using L2.Network.Config;
using L2.Network.Crypto;
using L2.Network.Transport;
using Microsoft.Extensions.Logging.Abstractions;

namespace L2.Integration.Tests.LoginServer.Support;

/// <summary>
/// The login half assembled without the host: the client listener, the link listener, the controller and the registry, with
/// in-memory tables. Every listener binds to a free loopback port, so tests can run side by side.
/// </summary>
internal sealed class LoginStack : IAsyncDisposable
{
    private readonly PacketExecutor _executor;
    private readonly ConnectionListener<LoginClient> _clients;
    private readonly GameLinkListener _link;

    private LoginStack(
        PacketExecutor executor,
        ConnectionListener<LoginClient> clients,
        GameLinkListener link,
        InMemoryAccountStore accounts,
        InMemoryGameServerStore games,
        GameServerRegistry registry)
    {
        _executor = executor;
        _clients = clients;
        _link = link;
        Accounts = accounts;
        Games = games;
        Registry = registry;
    }

    public InMemoryAccountStore Accounts { get; }

    public InMemoryGameServerStore Games { get; }

    public GameServerRegistry Registry { get; }

    public IPEndPoint ClientEndPoint => _clients.LocalEndPoint;

    public IPEndPoint LinkEndPoint => _link.LocalEndPoint;

    /// <summary>Starts the login half with the given rows in the <c>gameservers</c> table.</summary>
    public static LoginStack Start(params GameServerRow[] rows)
    {
        var time = TimeProvider.System;
        var config = new LoginServerConfig(
            ClientEndPoint: new IPEndPoint(IPAddress.Loopback, 0),
            LinkEndPoint: new IPEndPoint(IPAddress.Loopback, 0),
            AcceptNewGameServer: true,
            ShowLicence: true,
            AutoCreateAccounts: true,
            TryBeforeBan: 5,
            BlockAfterBan: TimeSpan.FromMinutes(15),
            Flood: new FloodSettings(false, 15, TimeSpan.FromMilliseconds(700), TimeSpan.FromMilliseconds(350), 50));
        var network = new NetworkConfig(
            ShutdownWaitTime: TimeSpan.FromSeconds(2),
            ThreadPriority: ThreadPriority.Normal,
            DropPackets: false,
            DropPacketThreshold: 250,
            ThreadPoolSize: 2,
            PacketBacklog: 256,
            ListenBacklog: 100);

        var accounts = new InMemoryAccountStore();
        var games = new InMemoryGameServerStore(rows);
        var registry = new GameServerRegistry(new ServerNameTable([new KeyValuePair<int, string>(1, "Bartz"), new KeyValuePair<int, string>(2, "Sieghardt")]));
        registry.Load(rows);
        var bans = new BannedIpList(time);
        var failures = new FailedLoginTracker();
        var throttle = new ConnectionThrottle(config.Flood, time);
        var controller = new LoginController(config, accounts, registry, bans, failures, time, NullLogger<LoginController>.Instance);
        var keys = new RsaKeyPool(2);
        var sessionKeys = new SessionKeyPool();
        var executor = new PacketExecutor(2, ThreadPriority.Normal, NullLogger.Instance);

        var link = new GameLinkListener(
            config.LinkEndPoint,
            throttle,
            stream => new L2.LoginServer.Link.GameLinkSession(
                stream,
                keys.Pick(),
                config,
                controller,
                registry,
                accounts,
                games,
                bans,
                NullLogger.Instance),
            NullLogger.Instance);
        link.Start();

        var clients = new ConnectionListener<LoginClient>(
            config.ClientEndPoint,
            socket => new LoginClient(socket, network, executor, NullLogger.Instance, controller, keys, sessionKeys),
            network,
            executor,
            NullLogger.Instance);
        clients.Start();

        return new LoginStack(executor, clients, link, accounts, games, registry);
    }

    public async ValueTask DisposeAsync()
    {
        await _clients.StopAsync();
        await _link.StopAsync();
        _link.Dispose();
        _executor.Dispose();
    }
}

/// <summary>An in-memory <c>accounts</c> table for the integration tests.</summary>
internal sealed class InMemoryAccountStore : IAccountStore
{
    public Dictionary<string, AccountRecord> Accounts { get; } = new(StringComparer.Ordinal);

    public void Add(string login, string password) => Accounts[login] = new AccountRecord(login, L2.Commons.Crypto.PasswordHasher.Hash(password), 0, 1);

    public Task<AccountRecord?> FindAsync(string login, CancellationToken cancellationToken) => Task.FromResult(Accounts.GetValueOrDefault(login));

    public Task<AccountRecord> CreateAsync(string login, string passwordHash, string address, CancellationToken cancellationToken)
    {
        var account = new AccountRecord(login, passwordHash, 0, 1);
        Accounts[login] = account;
        return Task.FromResult(account);
    }

    public Task<AddressRules> GetAddressRulesAsync(string login, CancellationToken cancellationToken) => Task.FromResult(new AddressRules([], []));

    public Task RecordLoginAsync(string login, string address, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SetLastServerAsync(string login, int serverId, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SetAccessLevelAsync(string login, int accessLevel, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SetTemporaryBanAsync(string login, long untilMilliseconds, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<bool> ChangePasswordAsync(string login, string currentHash, string newHash, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task SetTracertAsync(string login, string address, IReadOnlyList<string> hops, CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>An in-memory <c>gameservers</c> table for the integration tests.</summary>
internal sealed class InMemoryGameServerStore(IReadOnlyList<GameServerRow> rows) : IGameServerStore
{
    public List<GameServerRow> Inserted { get; } = [];

    public Task<IReadOnlyList<GameServerRow>> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(rows);

    public Task InsertAsync(int id, string hexId, string host, CancellationToken cancellationToken)
    {
        Inserted.Add(new GameServerRow(id, hexId, host));
        return Task.CompletedTask;
    }
}
