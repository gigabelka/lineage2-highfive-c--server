// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/controller/LoginController.java (the authenticated clients) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.LoginServer.Clients;
using L2.LoginServer.Session;

namespace L2.LoginServer.Login;

/// <summary>
/// The login session of one account: the session key, the client that holds it, and whether the client has joined a game
/// server. The fields that change after the login (the last server and the joined flag) are set from the client's thread and
/// read by the purge, so they are plain flags that a single writer changes.
/// </summary>
public sealed class AuthedSession(string login, SessionKey key, LoginClient? client, DateTimeOffset connectedAt, int accessLevel, int lastServer)
{
    public string Login => login;

    public SessionKey Key => key;

    /// <summary>The client that holds the session, or <c>null</c> when it is not known.</summary>
    public LoginClient? Client => client;

    public DateTimeOffset ConnectedAt => connectedAt;

    public int AccessLevel => accessLevel;

    public int LastServer { get; set; } = lastServer;

    /// <summary>Whether the client has been given the play pair for a game server.</summary>
    public bool Joined { get; set; }
}
