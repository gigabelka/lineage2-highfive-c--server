// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/data/GameServerTable.java (GameServerInfo) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.LoginServer.Link;

namespace L2.LoginServer.GameServers;

/// <summary>
/// One game server the login half knows. The identity (the id and the hex id) comes from the registration. While the server is
/// linked, its address, port, players and status are set. The fields change only under the lock of
/// <see cref="GameServerRegistry"/>.
/// </summary>
public sealed class GameServerInfo(int id, byte[] hexIdBytes)
{
    private readonly HashSet<string> _accountsInGame = new(StringComparer.Ordinal);

    /// <summary>The id the server has in the registry and in <c>servername.xml</c>.</summary>
    public int Id => id;

    /// <summary>The minimal two's-complement bytes of the hex id, as the server sent them on the link.</summary>
    public byte[] HexIdBytes => hexIdBytes;

    public bool IsAuthed { get; internal set; }

    /// <summary>The link session of the server while it is authenticated; otherwise <c>null</c>.</summary>
    public GameLinkSession? Link { get; internal set; }

    public int Port { get; internal set; }

    public int MaxPlayers { get; internal set; }

    /// <summary>The type bits of the server list entry: normal, relax, test, no label, creation restricted, event, free.</summary>
    public int ServerType { get; internal set; } = 1;

    public bool Brackets { get; internal set; }

    public int AgeLimit { get; internal set; }

    public GameServerStatus Status { get; internal set; } = GameServerStatus.Down;

    /// <summary>The address table the server sent with its registration, in the order it was sent.</summary>
    public IReadOnlyList<HostEntry> Hosts { get; internal set; } = [];

    /// <summary>The number of accounts the server reports as in game.</summary>
    public int PlayerCount => _accountsInGame.Count;

    internal bool HasAccountInGame(string login) => _accountsInGame.Contains(login);

    internal void AddAccounts(IEnumerable<string> logins)
    {
        foreach (var login in logins)
        {
            _accountsInGame.Add(login);
        }
    }

    internal void RemoveAccount(string login) => _accountsInGame.Remove(login);

    internal void ClearAccounts() => _accountsInGame.Clear();
}
