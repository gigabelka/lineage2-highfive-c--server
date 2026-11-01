using L2.GameServer.Link;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// The login half as the game half sees it, in memory. It records what the game sends. The test decides the answer to a play check by calling
/// <see cref="Respond"/>, and the kicks by calling <see cref="Kick"/>. Setting <see cref="IsUp"/> to false refuses the sends, as the real link does while
/// the login half is down.
/// </summary>
internal sealed class FakeLoginLink(int serverId) : ILoginLink
{
    private readonly object _lock = new();
    private readonly List<(string Account, int PlayOk1, int PlayOk2, int LoginOk1, int LoginOk2)> _authRequests = [];
    private readonly List<string> _inGame = [];
    private readonly List<string> _logouts = [];
    private readonly List<(string Account, string Address, long Until)> _temporaryBans = [];

    public bool IsUp { get; set; } = true;

    public bool IsConnected => IsUp;

    public int ServerId => serverId;

    public event Action<string, bool>? PlayerAuthResponded;

    public event Action<string>? KickRequested;

    public IReadOnlyList<(string Account, int PlayOk1, int PlayOk2, int LoginOk1, int LoginOk2)> AuthRequests
    {
        get
        {
            lock (_lock)
            {
                return _authRequests.ToList();
            }
        }
    }

    public IReadOnlyList<string> InGame
    {
        get
        {
            lock (_lock)
            {
                return _inGame.ToList();
            }
        }
    }

    public IReadOnlyList<string> Logouts
    {
        get
        {
            lock (_lock)
            {
                return _logouts.ToList();
            }
        }
    }

    /// <summary>Raises the login half's answer to a play check, on the calling thread.</summary>
    public void Respond(string account, bool accepted) => PlayerAuthResponded?.Invoke(account, accepted);

    /// <summary>Raises the login half's kick of an account, on the calling thread.</summary>
    public void Kick(string account) => KickRequested?.Invoke(account);

    public bool SendPlayerInGame(IReadOnlyList<string> accounts)
    {
        lock (_lock)
        {
            if (!IsUp)
            {
                return false;
            }

            _inGame.AddRange(accounts);
            return true;
        }
    }

    public bool SendPlayerLogout(string account)
    {
        lock (_lock)
        {
            if (!IsUp)
            {
                return false;
            }

            _logouts.Add(account);
            _inGame.Remove(account);
            return true;
        }
    }

    public bool SendPlayerAuthRequest(string account, int playOk1, int playOk2, int loginOk1, int loginOk2)
    {
        lock (_lock)
        {
            if (!IsUp)
            {
                return false;
            }

            _authRequests.Add((account, playOk1, playOk2, loginOk1, loginOk2));
            return true;
        }
    }

    public bool SendServerStatus(IReadOnlyList<(int Type, int Value)> attributes) => IsUp;

    public bool SendTempBan(string account, string address, long untilMilliseconds)
    {
        lock (_lock)
        {
            if (!IsUp)
            {
                return false;
            }

            _temporaryBans.Add((account, address, untilMilliseconds));
            return true;
        }
    }

    /// <summary>The temporary bans the game half asked for, as the login half would apply them.</summary>
    public IReadOnlyList<(string Account, string Address, long Until)> TemporaryBans
    {
        get
        {
            lock (_lock)
            {
                return _temporaryBans.ToList();
            }
        }
    }
}
