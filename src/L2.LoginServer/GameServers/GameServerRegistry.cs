// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/data/GameServerTable.java and java/org/l2jmobius/loginserver/network/gameserverpackets/receive/GameServerAuth.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net;
using L2.Network.Link;
using L2.LoginServer.Link;

namespace L2.LoginServer.GameServers;

/// <summary>
/// The game servers the login half knows, by id. The registry decides registrations and tracks which server is linked, which
/// accounts are in game on it, and what the server list shows. Every method takes the registry lock, so the link sessions and
/// the client sessions can use it from their own threads.
/// </summary>
public sealed class GameServerRegistry(ServerNameTable names)
{
    private readonly object _gate = new();
    private readonly Dictionary<int, GameServerInfo> _servers = [];

    /// <summary>Adds the servers of the <c>gameservers</c> table. They start down and not authenticated.</summary>
    public void Load(IEnumerable<GameServerRow> rows)
    {
        lock (_gate)
        {
            foreach (var row in rows)
            {
                _servers[row.Id] = new GameServerInfo(row.Id, L2.Commons.Ids.HexId.FromHex(row.HexId));
            }
        }
    }

    /// <summary>The name of a server for the authentication reply.</summary>
    public string NameOf(int id) => names.NameOf(id) ?? $"GameServer {id}";

    /// <summary>
    /// Decides a registration the way the reference's <c>GameServerAuth</c> does. A new id is added here, and the caller stores it
    /// in the database when <see cref="RegistrationResult.IsNew"/> is set.
    /// </summary>
    public RegistrationResult Register(int desiredId, byte[] hexId, bool acceptNewGameServer, bool acceptAlternateId)
    {
        lock (_gate)
        {
            if (!_servers.TryGetValue(desiredId, out var known))
            {
                if (!acceptNewGameServer)
                {
                    return RegistrationResult.Refused(LoginServerFailReason.WrongHexId);
                }

                var created = new GameServerInfo(desiredId, hexId);
                _servers[desiredId] = created;
                return RegistrationResult.Accepted(created, isNew: true);
            }

            if (known.HexIdBytes.AsSpan().SequenceEqual(hexId))
            {
                return known.IsAuthed
                    ? RegistrationResult.Refused(LoginServerFailReason.AlreadyLoggedIn)
                    : RegistrationResult.Accepted(known, isNew: false);
            }

            if (!acceptNewGameServer || !acceptAlternateId)
            {
                return RegistrationResult.Refused(LoginServerFailReason.WrongHexId);
            }

            // registerWithFirstAvailableId: the lowest id of the name table that no server holds.
            foreach (var candidate in names.Ids)
            {
                if (_servers.ContainsKey(candidate))
                {
                    continue;
                }

                var alternative = new GameServerInfo(candidate, hexId);
                _servers[candidate] = alternative;
                return RegistrationResult.Accepted(alternative, isNew: true);
            }

            return RegistrationResult.Refused(LoginServerFailReason.NoFreeId);
        }
    }

    /// <summary>Marks a registered server as linked on <paramref name="link"/>, with its port, players and address table.</summary>
    public void Attach(GameServerInfo info, GameLinkSession link, int port, int maxPlayers, IReadOnlyList<HostEntry> hosts)
    {
        lock (_gate)
        {
            info.IsAuthed = true;
            info.Link = link;
            info.Port = port;
            info.MaxPlayers = maxPlayers;
            info.Hosts = hosts;
        }
    }

    /// <summary>
    /// Marks the server down when the link that was attached to it ends. The accounts it reported are released. A link that is
    /// no longer the attached one (a newer one took over) changes nothing.
    /// </summary>
    public void Detach(GameServerInfo info, GameLinkSession link)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(info.Link, link))
            {
                return;
            }

            info.IsAuthed = false;
            info.Link = null;
            info.Port = 0;
            info.Status = GameServerStatus.Down;
            info.ClearAccounts();
        }
    }

    /// <summary>Applies the attributes of a <c>ServerStatus</c> packet. Unknown attributes are ignored.</summary>
    public void ApplyStatus(GameServerInfo info, IEnumerable<(int Type, int Value)> attributes)
    {
        lock (_gate)
        {
            foreach (var (type, value) in attributes)
            {
                switch (type)
                {
                    case ServerStatusAttributes.Status:
                        info.Status = Enum.IsDefined(typeof(GameServerStatus), value) ? (GameServerStatus)value : GameServerStatus.Auto;
                        break;
                    case ServerStatusAttributes.Type:
                        info.ServerType = value;
                        break;
                    case ServerStatusAttributes.Brackets:
                        info.Brackets = value != 0;
                        break;
                    case ServerStatusAttributes.MaxPlayers:
                        info.MaxPlayers = value;
                        break;
                    case ServerStatusAttributes.Age:
                        info.AgeLimit = value;
                        break;
                }
            }
        }
    }

    /// <summary>Records accounts that the server reports as in game.</summary>
    public void AddPlayers(GameServerInfo info, IEnumerable<string> logins)
    {
        lock (_gate)
        {
            info.AddAccounts(logins);
        }
    }

    public void RemovePlayer(GameServerInfo info, string login)
    {
        lock (_gate)
        {
            info.RemoveAccount(login);
        }
    }

    /// <summary>The link of the server that reports <paramref name="login"/> as in game, or <c>null</c>.</summary>
    public GameLinkSession? FindLinkWithAccount(string login)
    {
        lock (_gate)
        {
            return _servers.Values.FirstOrDefault(info => info.Link is not null && info.HasAccountInGame(login))?.Link;
        }
    }

    /// <summary>The links of every authenticated server, for requests that all of them answer.</summary>
    public IReadOnlyList<GameLinkSession> AuthenticatedLinks()
    {
        lock (_gate)
        {
            return _servers.Values.Where(info => info.Link is not null).Select(info => info.Link!).ToArray();
        }
    }

    /// <summary>
    /// Whether a client of <paramref name="accessLevel"/> may enter server <paramref name="serverId"/>. A down or unauthenticated
    /// server refuses everyone. A server in GM-only mode, or one that is full, admits only access level above zero. The rule is the
    /// reference's <c>canLogin</c>.
    /// </summary>
    public bool CanLogin(int serverId, int accessLevel)
    {
        lock (_gate)
        {
            if (!_servers.TryGetValue(serverId, out var info) || !info.IsAuthed || info.Status == GameServerStatus.Down)
            {
                return false;
            }

            var restricted = info.Status == GameServerStatus.GmOnly || info.PlayerCount >= info.MaxPlayers;
            return restricted ? accessLevel > 0 : accessLevel >= 0;
        }
    }

    /// <summary>The entries of the server list for a client at <paramref name="client"/>, in id order.</summary>
    public IReadOnlyList<ServerEntry> Entries(IPAddress client)
    {
        lock (_gate)
        {
            return _servers.Values
                .OrderBy(info => info.Id)
                .Select(info => new ServerEntry(
                    info.Id,
                    ResolveAddress(info, client),
                    info.Port,
                    info.AgeLimit,
                    info.PlayerCount,
                    info.MaxPlayers,
                    info.Status,
                    info.ServerType,
                    info.Brackets))
                .ToArray();
        }
    }

    /// <summary>
    /// The address a client should use for a server: the first entry of the server's table whose subnet holds the client, or the
    /// loopback address when none matches. The reference does the same, because an unmatched lookup falls to loopback.
    /// </summary>
    private static string ResolveAddress(GameServerInfo info, IPAddress client)
    {
        foreach (var host in info.Hosts)
        {
            if (host.Subnet.Contains(client))
            {
                return host.Address;
            }
        }

        return "127.0.0.1";
    }
}

/// <summary>The outcome of a registration. A refused registration carries the reason that the link reports.</summary>
public sealed record RegistrationResult(GameServerInfo? Info, bool IsNew, LoginServerFailReason? Refusal)
{
    public static RegistrationResult Accepted(GameServerInfo info, bool isNew) => new(info, isNew, null);

    public static RegistrationResult Refused(LoginServerFailReason reason) => new(null, false, reason);
}

/// <summary>One server as the server list shows it.</summary>
public sealed record ServerEntry(
    int Id,
    string Address,
    int Port,
    int AgeLimit,
    int CurrentPlayers,
    int MaxPlayers,
    GameServerStatus Status,
    int ServerType,
    bool Brackets);
