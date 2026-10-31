// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/controller/LoginController.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using System.Net;
using L2.Commons.Crypto;
using L2.LoginServer.Accounts;
using L2.LoginServer.Clients;
using L2.LoginServer.Config;
using L2.LoginServer.GameServers;
using L2.LoginServer.Security;
using L2.LoginServer.Session;
using Microsoft.Extensions.Logging;

namespace L2.LoginServer.Login;

/// <summary>The outcome of a login check, in the order the reference checks them.</summary>
public enum AuthOutcome
{
    Success,
    InvalidPassword,
    Banned,
    RestrictedIp,
    AlreadyOnGameServer,
    AlreadyOnLoginServer,
}

/// <summary>The result of <see cref="LoginController.AuthenticateAsync"/>. The session key is present only on success.</summary>
public sealed record AuthResult(AuthOutcome Outcome, AccountRecord? Account, SessionKey? Session);

/// <summary>The characters an account has on one game server, as the game server reported them.</summary>
/// <param name="Count">The number of characters.</param>
/// <param name="DeleteTimes">When each character that is pending deletion will be deleted, in Unix milliseconds.</param>
public sealed record CharacterSummary(int Count, IReadOnlyList<long> DeleteTimes);

/// <summary>
/// The login stage of the login server: checks a login, issues the session keys, keeps the accounts that are logged in, and
/// answers the server list and the play requests. The reference's controller keeps the same state under one lock; here each
/// collection is concurrent and the account checks follow the reference's order.
/// </summary>
public sealed class LoginController(
    LoginServerConfig config,
    IAccountStore accounts,
    GameServerRegistry servers,
    BannedIpList bans,
    FailedLoginTracker failures,
    TimeProvider time,
    ILogger<LoginController> logger)
{
    /// <summary>How long a client may stay in the login stage without choosing a server before it is dropped.</summary>
    public static readonly TimeSpan LoginTimeout = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, AuthedSession> _authed = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string Login, int ServerId), CharacterSummary> _characters = new();

    /// <summary>Whether the client receives a <c>LoginOk</c> and so presents its login pair.</summary>
    public bool ShowLicence => config.ShowLicence;

    public bool IsAddressBanned(IPAddress address) => bans.IsBanned(address);

    /// <summary>
    /// Checks a login the way the reference's <c>RequestAuthLogin</c> does: the password, the access level, the address rules, the
    /// game server that already holds the account, and the other login sessions. On success a session is registered for the
    /// client. Accounts are compared in lower case.
    /// </summary>
    public async Task<AuthResult> AuthenticateAsync(LoginClient? client, string login, string password, IPAddress address, CancellationToken cancellationToken)
    {
        var name = login.ToLowerInvariant();
        var text = address.MapToIPv4().ToString();

        var account = await accounts.FindAsync(name, cancellationToken);
        if (account is null)
        {
            if (!config.AutoCreateAccounts)
            {
                return RecordFailure(address);
            }

            account = await accounts.CreateAsync(name, PasswordHasher.Hash(password), text, cancellationToken);
            logger.LogInformation("Created account {Login} from {Address}.", name, text);
        }
        else if (!PasswordHasher.Verify(password, account.PasswordHash))
        {
            return RecordFailure(address);
        }

        failures.Reset(text);
        if (account.AccessLevel < 0)
        {
            return new AuthResult(AuthOutcome.Banned, account, null);
        }

        var rules = await accounts.GetAddressRulesAsync(name, cancellationToken);
        if (!rules.Permits(text))
        {
            return new AuthResult(AuthOutcome.RestrictedIp, account, null);
        }

        // The reference records the login before it checks the other sessions, so a refused login still updates the row.
        await accounts.RecordLoginAsync(name, text, cancellationToken);

        if (servers.FindLinkWithAccount(name) is { } link)
        {
            link.SendKick(name);
            return new AuthResult(AuthOutcome.AlreadyOnGameServer, account, null);
        }

        var session = new AuthedSession(name, SessionKey.Create(), client, time.GetUtcNow(), account.AccessLevel, account.LastServer);
        if (!_authed.TryAdd(name, session))
        {
            // Two logins for one account: both are refused, and the first one is told why and removed.
            if (_authed.TryGetValue(name, out var previous) && _authed.TryRemove(new KeyValuePair<string, AuthedSession>(name, previous)))
            {
                previous.Client?.Kick(LoginFailReason.AccountInUse);
            }

            return new AuthResult(AuthOutcome.AlreadyOnLoginServer, account, null);
        }

        foreach (var authedLink in servers.AuthenticatedLinks())
        {
            authedLink.SendRequestCharacters(name);
        }

        return new AuthResult(AuthOutcome.Success, account, session.Key);
    }

    /// <summary>The login session of an account, when it is in the login stage.</summary>
    public AuthedSession? FindSession(string login) => _authed.GetValueOrDefault(login);

    /// <summary>
    /// Ends the login session when a game server presents the play pair that was issued. This is the reference's
    /// <c>PlayerAuthRequest</c>: the session is removed on a match.
    /// </summary>
    public bool AuthorizePlay(string login, SessionKey presented)
    {
        if (!_authed.TryGetValue(login, out var session) || !session.Key.Matches(presented, config.ShowLicence))
        {
            return false;
        }

        _authed.TryRemove(new KeyValuePair<string, AuthedSession>(login, session));
        return true;
    }

    /// <summary>
    /// The play pair for a client that chose a server, or <c>null</c> when the server refuses it. A change of server is stored.
    /// The session is marked as joined, so the connection may close without ending the session.
    /// </summary>
    public async Task<SessionKey?> RequestPlayAsync(string login, int serverId, CancellationToken cancellationToken)
    {
        if (!_authed.TryGetValue(login, out var session) || !servers.CanLogin(serverId, session.AccessLevel))
        {
            return null;
        }

        if (session.LastServer != serverId)
        {
            await accounts.SetLastServerAsync(login, serverId, cancellationToken);
            session.LastServer = serverId;
        }

        session.Joined = true;
        return session.Key;
    }

    /// <summary>Removes the login session of an account, when a game server reports that the account has entered or left.</summary>
    public void RemoveSession(string login) => _authed.TryRemove(login, out _);

    /// <summary>Stores the characters a game server reported for an account.</summary>
    public void SetCharacters(string login, int serverId, CharacterSummary summary) => _characters[(login, serverId)] = summary;

    /// <summary>The server list for a client. Servers in GM-only mode are hidden from clients below access level one.</summary>
    public ServerListData BuildServerList(string login, int accessLevel, int lastServer, IPAddress client)
    {
        var items = servers.Entries(client)
            .Where(entry => !(entry.Status == GameServerStatus.GmOnly && accessLevel < 1))
            .Select(entry => new ServerListItem(entry, IsUp(entry, accessLevel)))
            .ToArray();
        var characters = _characters
            .Where(pair => pair.Key.Login == login)
            .Select(pair => new CharacterCount(pair.Key.ServerId, pair.Value))
            .ToArray();
        return new ServerListData(items, lastServer, characters, time.GetUtcNow().ToUnixTimeMilliseconds());
    }

    /// <summary>
    /// A server shows as down to a client below access level zero, and to a client at level zero when the server is in GM-only mode.
    /// </summary>
    private static bool IsUp(ServerEntry entry, int accessLevel)
    {
        if (entry.Status == GameServerStatus.Down || accessLevel < 0)
        {
            return false;
        }

        return entry.Status != GameServerStatus.GmOnly || accessLevel > 0;
    }

    /// <summary>
    /// Drops the login sessions that stayed in the login stage too long, and the ones whose client has gone. The reference does the
    /// same every five minutes.
    /// </summary>
    public void PurgeStaleSessions()
    {
        var now = time.GetUtcNow();
        foreach (var (login, session) in _authed)
        {
            var expired = !session.Joined && now - session.ConnectedAt >= LoginTimeout;
            var disconnected = session.Client is { IsConnected: false };
            if (!expired && !disconnected)
            {
                continue;
            }

            if (!_authed.TryRemove(new KeyValuePair<string, AuthedSession>(login, session)))
            {
                continue;
            }

            if (expired && session.Client is { IsConnected: true } client)
            {
                client.Kick(LoginFailReason.AccessFailed);
            }
        }
    }

    /// <summary>
    /// Ends the login session of a client that disconnects before it joined a game server. A client that has joined keeps its
    /// session, because the game server finishes the login.
    /// </summary>
    public void OnClientDisconnected(LoginClient client)
    {
        if (client.Account is not { } login || !_authed.TryGetValue(login, out var session) || session.Client != client || session.Joined)
        {
            return;
        }

        _authed.TryRemove(new KeyValuePair<string, AuthedSession>(login, session));
    }

    private AuthResult RecordFailure(IPAddress address)
    {
        if (failures.RecordFailure(address.MapToIPv4().ToString(), config.TryBeforeBan))
        {
            bans.BanFor(address, config.BlockAfterBan);
            logger.LogWarning("Address {Address} is banned for {Duration} after too many failed logins.", address, config.BlockAfterBan);
        }

        return new AuthResult(AuthOutcome.InvalidPassword, null, null);
    }
}
