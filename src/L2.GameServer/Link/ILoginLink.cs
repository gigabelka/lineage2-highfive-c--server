#nullable enable
namespace L2.GameServer.Link;

/// <summary>
/// The game server's side of the link to the login half, for the parts of the game that use it. Each send returns whether the
/// packet was queued; while the link is down nothing is queued. The events report what the login half decides.
/// </summary>
public interface ILoginLink
{
    /// <summary>Whether the registration is accepted and the link is up.</summary>
    bool IsConnected { get; }

    /// <summary>
    /// The id this server has on the login half: the one it assigned in the registration reply, or the requested one until a reply comes. Clients
    /// are told this id in their key packet.
    /// </summary>
    int ServerId { get; }

    /// <summary>Raised with the account and the decision, when the login half answers a play request.</summary>
    event Action<string, bool>? PlayerAuthResponded;

    /// <summary>Raised with the account, when the login half asks for the account to be kicked from this server.</summary>
    event Action<string>? KickRequested;

    bool SendPlayerInGame(IReadOnlyList<string> accounts);

    bool SendPlayerLogout(string account);

    /// <summary>Asks the login half to check the play pair of a client that enters the game.</summary>
    bool SendPlayerAuthRequest(string account, int playOk1, int playOk2, int loginOk1, int loginOk2);

    bool SendServerStatus(IReadOnlyList<(int Type, int Value)> attributes);

    /// <summary>
    /// Asks the login half to ban an account and an address until an absolute time in Unix milliseconds, as the reference's <c>TempBan</c> packet does.
    /// The second password and the flood protection use it.
    /// </summary>
    bool SendTempBan(string account, string address, long untilMilliseconds);
}
