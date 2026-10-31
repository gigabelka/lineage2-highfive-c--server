// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/LoginServer.java (PROTOCOL_REV), java/org/l2jmobius/loginserver/GameServerThread.java (the initial key) and java/org/l2jmobius/loginserver/network/gameserverpackets/send/LoginServerFail.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.Network.Link;

/// <summary>The constants that both halves of the inter-server link share.</summary>
public static class LinkProtocol
{
    /// <summary>The revision the login half sends in <c>InitLS</c>. The game half refuses any other value.</summary>
    public const int Revision = 0x0106;

    /// <summary>
    /// The Blowfish key both halves use until the RSA exchange. The trailing NUL is part of the key, as in the reference:
    /// 21 characters and a zero byte.
    /// </summary>
    public static ReadOnlySpan<byte> InitialKey => "_;v.]05-31!|+-%xT!^[$\0"u8;
}

/// <summary>
/// The attribute ids of the game half's <c>ServerStatus</c> packet. The age is <c>0x06</c> here. The reference's game half
/// sends <c>0x05</c>, which the login half reads as its test-server flag and ignores; the port uses one value on both sides.
/// </summary>
public static class ServerStatusAttributes
{
    public const int Status = 0x01;
    public const int Type = 0x02;
    public const int Brackets = 0x03;
    public const int MaxPlayers = 0x04;
    public const int Age = 0x06;
}

/// <summary>The reasons the login half gives in <c>LoginServerFail</c> before it closes a link.</summary>
public enum LoginServerFailReason : byte
{
    IpBanned = 1,
    IpReserved = 2,
    WrongHexId = 3,
    IdReserved = 4,
    NoFreeId = 5,
    NotAuthed = 6,
    AlreadyLoggedIn = 7,
}

/// <summary>A link frame or packet that does not follow the protocol. The session that raised it is closed.</summary>
public sealed class LinkProtocolException(string message) : Exception(message);
