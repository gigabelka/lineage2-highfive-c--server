#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/LoginServerThread.java (addGameServerLogin, addWaitingClientAndSendRequest, the PlayerAuthResponse branch, sendLogout and doKickPlayer) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Link;

namespace L2.GameServer.Clients;

/// <summary>The four values of a play request, as the client sent them.</summary>
public readonly record struct GameSessionKey(int PlayOk1, int PlayOk2, int LoginOk1, int LoginOk2);

/// <summary>What became of a play check that a client asked for.</summary>
public enum GameAuthBegin
{
    /// <summary>The check was sent to the login half, and the client waits for the answer.</summary>
    Started,

    /// <summary>The account is already on this server, waiting or in game.</summary>
    AlreadyInGame,

    /// <summary>The login half cannot be asked while the link is down.</summary>
    LinkDown,
}

/// <summary>
/// The accounts this server holds: those waiting for the login half's answer and those it accepted. An account already held is refused, so one
/// account cannot play twice on this server. Every change runs under one lock, and the link is written inside it; a write to the link only queues a
/// packet, so the lock is never held for long.
/// </summary>
/// <remarks>
/// The reference keeps the two sets in two structures and removes a waiting client from one of them on disconnect. Here one table holds both states,
/// so a disconnect and an answer cannot race into a state where the login half is told two different things.
/// </remarks>
public sealed class GameAuthentication
{
    private readonly ILoginLink _link;
    private readonly object _lock = new();
    private readonly Dictionary<string, Entry> _accounts = new(StringComparer.Ordinal);

    public GameAuthentication(ILoginLink link)
    {
        _link = link;
        link.PlayerAuthResponded += OnAuthResponse;
        link.KickRequested += OnKickRequested;
    }

    private sealed record Entry(GameClient Client, GameSessionKey Key, bool Accepted);

    /// <summary>Starts the play check of a client. The account is held from now until the answer, or until the client leaves.</summary>
    public GameAuthBegin Begin(string account, GameClient client, GameSessionKey key)
    {
        lock (_lock)
        {
            if (_accounts.ContainsKey(account))
            {
                return GameAuthBegin.AlreadyInGame;
            }

            _accounts.Add(account, new Entry(client, key, Accepted: false));
            if (_link.SendPlayerAuthRequest(account, key.PlayOk1, key.PlayOk2, key.LoginOk1, key.LoginOk2))
            {
                return GameAuthBegin.Started;
            }

            _accounts.Remove(account);
            return GameAuthBegin.LinkDown;
        }
    }

    /// <summary>
    /// Runs on the link's thread when the login half answers. An answer for an account that is not waiting is ignored. An accepted client that has
    /// already left is released, so the login half does not keep it as playing.
    /// </summary>
    private void OnAuthResponse(string account, bool accepted)
    {
        lock (_lock)
        {
            if (!_accounts.TryGetValue(account, out var entry) || entry.Accepted)
            {
                return;
            }

            if (accepted && entry.Client.IsConnected)
            {
                _accounts[account] = entry with { Accepted = true };
                entry.Client.Accept(entry.Key);
                _link.SendPlayerInGame([account]);
                return;
            }

            _accounts.Remove(account);
            _link.SendPlayerLogout(account);
            if (!accepted)
            {
                entry.Client.Close(new LoginFailPacket(GameLoginFailReason.SystemErrorLoginLater));
            }
        }
    }

    /// <summary>
    /// Runs on the link's thread when the login half asks for an account to be kicked. The account is released and its client, if this server holds
    /// one, is disconnected; the disconnect saves the character. The logout goes to the login half even when no such account is held, as the reference's
    /// <c>sendLogout</c> does. The client is disconnected outside the lock, because the disconnect runs the release, which takes the lock.
    /// </summary>
    private void OnKickRequested(string account)
    {
        GameClient? client = null;
        lock (_lock)
        {
            if (_accounts.Remove(account, out var entry))
            {
                client = entry.Client;
            }

            _link.SendPlayerLogout(account);
        }

        client?.Disconnect();
    }

    /// <summary>
    /// Runs when a client's connection closes, in any state. The account the client held is released and the login half is told, as the reference
    /// does. The client is found by identity, because the account name may not be set yet when the connection drops.
    /// </summary>
    internal void OnClientDisconnected(GameClient client)
    {
        lock (_lock)
        {
            string? account = null;
            foreach (var (name, entry) in _accounts)
            {
                if (ReferenceEquals(entry.Client, client))
                {
                    account = name;
                    break;
                }
            }

            if (account is null)
            {
                return;
            }

            _accounts.Remove(account);
            _link.SendPlayerLogout(account);
        }
    }
}
