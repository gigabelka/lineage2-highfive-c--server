// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/controller/LoginController.java and java/org/l2jmobius/loginserver/network/gameserverpackets/receive/{RequestTempBan,ChangePassword,PlayerTracert,ChangeAccessLevel}.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using Dapper;
using L2.Commons.Database;

namespace L2.LoginServer.Accounts;

/// <summary>
/// The <c>accounts</c>, <c>accounts_ipauth</c> and <c>account_data</c> tables. Each statement is kept beside the method that runs
/// it and names the reference statement it follows.
/// </summary>
public sealed class MySqlAccountStore(IDbConnectionFactory connections, TimeProvider time) : IAccountStore
{
    // LoginController.java:62. The reference compares the current time with ban_temp as strings. The stored value is always a
    // number, so comparing numbers gives the same answer and does not depend on the order of the digits.
    private const string FindSql = """
        SELECT login AS Login,
               IFNULL(password, '') AS PasswordHash,
               IF(@now > CAST(value AS SIGNED) OR value IS NULL, accessLevel, -1) AS AccessLevel,
               lastServer AS LastServer
        FROM accounts
        LEFT JOIN account_data ON account_name = login AND var = 'ban_temp'
        WHERE login = @login
        """;

    // LoginController.java:243-267, the automatic account creation.
    private const string CreateSql =
        "INSERT INTO accounts (login, password, lastactive, accessLevel, lastIP) VALUES (@login, @passwordHash, @now, 0, @address)";

    private const string IpRulesSql = "SELECT ip AS Ip, type AS Type FROM accounts_ipauth WHERE login = @login";

    private const string RecordLoginSql = "UPDATE accounts SET lastactive = @now, lastIP = @address WHERE login = @login";

    private const string LastServerSql = "UPDATE accounts SET lastServer = @serverId WHERE login = @login";

    private const string AccessLevelSql = "UPDATE accounts SET accessLevel = @accessLevel WHERE login = @login";

    // RequestTempBan.java: INSERT INTO account_data VALUES (?, 'ban_temp', ?) ON DUPLICATE KEY UPDATE value=?
    private const string TemporaryBanSql =
        "INSERT INTO account_data (account_name, var, value) VALUES (@login, 'ban_temp', @value) ON DUPLICATE KEY UPDATE value = @value";

    // ChangePassword.java:60
    private const string ChangePasswordSql = "UPDATE accounts SET password = @newHash WHERE login = @login AND password = @currentHash";

    // PlayerTracert.java: the address and the four hops of the client.
    private const string TracertSql =
        "UPDATE accounts SET pcIp = @address, hop1 = @hop1, hop2 = @hop2, hop3 = @hop3, hop4 = @hop4 WHERE login = @login";

    public async Task<AccountRecord?> FindAsync(string login, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        var row = await connection.QueryFirstOrDefaultAsync<AccountRow>(
            new CommandDefinition(FindSql, new { login, now = NowMilliseconds() }, cancellationToken: cancellationToken));
        return row is null ? null : new AccountRecord(row.Login, row.PasswordHash, row.AccessLevel, row.LastServer);
    }

    public async Task<AccountRecord> CreateAsync(string login, string passwordHash, string address, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            CreateSql,
            new { login, passwordHash, now = NowMilliseconds(), address },
            cancellationToken: cancellationToken));
        return new AccountRecord(login, passwordHash, 0, 1);
    }

    public async Task<AddressRules> GetAddressRulesAsync(string login, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        var rows = (await connection.QueryAsync<IpAuthRow>(
            new CommandDefinition(IpRulesSql, new { login }, cancellationToken: cancellationToken))).ToList();
        return new AddressRules(
            rows.Where(row => row.Type == "allow").Select(row => row.Ip).ToArray(),
            rows.Where(row => row.Type == "deny").Select(row => row.Ip).ToArray());
    }

    public async Task RecordLoginAsync(string login, string address, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            RecordLoginSql,
            new { login, address, now = NowMilliseconds() },
            cancellationToken: cancellationToken));
    }

    public async Task SetLastServerAsync(string login, int serverId, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(LastServerSql, new { login, serverId }, cancellationToken: cancellationToken));
    }

    public async Task SetAccessLevelAsync(string login, int accessLevel, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(AccessLevelSql, new { login, accessLevel }, cancellationToken: cancellationToken));
    }

    public async Task SetTemporaryBanAsync(string login, long untilMilliseconds, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        var value = untilMilliseconds.ToString(CultureInfo.InvariantCulture);
        await connection.ExecuteAsync(new CommandDefinition(TemporaryBanSql, new { login, value }, cancellationToken: cancellationToken));
    }

    public async Task<bool> ChangePasswordAsync(string login, string currentHash, string newHash, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        var changed = await connection.ExecuteAsync(new CommandDefinition(
            ChangePasswordSql,
            new { login, currentHash, newHash },
            cancellationToken: cancellationToken));
        return changed > 0;
    }

    public async Task SetTracertAsync(string login, string address, IReadOnlyList<string> hops, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            TracertSql,
            new
            {
                login,
                address,
                hop1 = HopAt(hops, 0),
                hop2 = HopAt(hops, 1),
                hop3 = HopAt(hops, 2),
                hop4 = HopAt(hops, 3),
            },
            cancellationToken: cancellationToken));
    }

    private long NowMilliseconds() => time.GetUtcNow().ToUnixTimeMilliseconds();

    private static string HopAt(IReadOnlyList<string> hops, int index) => index < hops.Count ? hops[index] : string.Empty;
}
