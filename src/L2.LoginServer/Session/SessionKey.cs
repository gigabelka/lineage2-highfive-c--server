// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/controller/SessionKey.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Security.Cryptography;

namespace L2.LoginServer.Session;

/// <summary>
/// The four values the login server issues for one login: a pair for the login stage and a pair for the play stage. The client
/// presents the login pair to the login server, and the game server presents the play pair when the client enters. The values
/// come from <see cref="RandomNumberGenerator"/>; the reference uses a generator that is not cryptographic.
/// </summary>
public readonly record struct SessionKey(int LoginOk1, int LoginOk2, int PlayOk1, int PlayOk2)
{
    public static SessionKey Create() => new(RandomInt(), RandomInt(), RandomInt(), RandomInt());

    /// <summary>Whether the login pair matches the one that was issued.</summary>
    public bool HasLoginPair(int loginOk1, int loginOk2) => LoginOk1 == loginOk1 && LoginOk2 == loginOk2;

    /// <summary>
    /// Compares two keys the way the reference's <c>SessionKey.equals</c> does: the play pair always, and the login pair when
    /// <paramref name="checkLoginPair"/> is set, which the reference derives from <c>ShowLicence</c>.
    /// </summary>
    public bool Matches(SessionKey other, bool checkLoginPair) =>
        PlayOk1 == other.PlayOk1
        && PlayOk2 == other.PlayOk2
        && (!checkLoginPair || (LoginOk1 == other.LoginOk1 && LoginOk2 == other.LoginOk2));

    private static int RandomInt() => RandomNumberGenerator.GetInt32(int.MinValue, int.MaxValue);
}
