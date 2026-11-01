#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/FloodProtectorAction.java (the client side: the immunity of a game master, the
// description of the client in the log, and the kick and the ban the punishment applies) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Security;

/// <summary>
/// What a flood protector needs from the connection it protects. The game client implements it; a test can implement it without a socket.
/// </summary>
public interface IFloodProtectedClient
{
    /// <summary>Whether the character in the world is a game master, who is never flood protected, as in the reference.</summary>
    bool IsGameMaster { get; }

    /// <summary>The client as the flooding log names it: the character and its object id, the account, or the address.</summary>
    string DescribeClient();

    /// <summary>Closes the connection, which saves the character, as the reference's punishment kick does.</summary>
    void Kick();

    /// <summary>Bans the account at the login half until <paramref name="duration"/> has passed, and then closes the connection.</summary>
    void BanAccount(TimeSpan duration);
}
