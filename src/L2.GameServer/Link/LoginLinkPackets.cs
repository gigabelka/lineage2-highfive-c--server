#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/loginserverpackets/{send,receive}/*.java and java/org/l2jmobius/gameserver/LoginServerThread.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Link;
using L2.Network.Packets;

namespace L2.GameServer.Link;

/// <summary>The opcodes the game server sends to the login server.</summary>
internal static class GameLinkOpcodes
{
    public const byte BlowFishKey = 0x00;
    public const byte GameServerAuth = 0x01;
    public const byte PlayerInGame = 0x02;
    public const byte PlayerLogout = 0x03;
    public const byte PlayerAuthRequest = 0x05;
    public const byte ServerStatus = 0x06;
    public const byte ReplyCharacters = 0x08;
    public const byte TempBan = 0x0A;
}

/// <summary>The opcodes the login server sends to the game server.</summary>
internal static class GameLinkIncomingOpcodes
{
    public const byte InitLs = 0x00;
    public const byte LoginServerFail = 0x01;
    public const byte AuthResponse = 0x02;
    public const byte PlayerAuthResponse = 0x03;
    public const byte KickPlayer = 0x04;
    public const byte RequestCharacters = 0x05;
    public const byte ChangePasswordResponse = 0x06;
}

/// <summary>The packets the game server writes. Each returns the payload, which the link frames and encrypts.</summary>
internal static class GameLinkPacketWriter
{
    /// <summary>The key packet: the link key encrypted with the login half's modulus, as one RSA block.</summary>
    public static byte[] BlowFishKey(ReadOnlySpan<byte> encryptedKey)
    {
        var writer = new PacketWriter();
        writer.WriteByte(GameLinkOpcodes.BlowFishKey);
        writer.WriteInt32(encryptedKey.Length);
        writer.WriteBytes(encryptedKey);
        return writer.Written.ToArray();
    }

    public static byte[] GameServerAuth(
        int desiredId,
        bool acceptAlternateId,
        int port,
        int maxPlayers,
        ReadOnlySpan<byte> hexId,
        IReadOnlyList<(string Subnet, string Address)> pairs)
    {
        var writer = new PacketWriter();
        writer.WriteByte(GameLinkOpcodes.GameServerAuth);
        writer.WriteByte((byte)desiredId);
        writer.WriteByte((byte)(acceptAlternateId ? 1 : 0));
        writer.WriteByte(0);
        writer.WriteInt16((short)port);
        writer.WriteInt32(maxPlayers);
        writer.WriteInt32(hexId.Length);
        writer.WriteBytes(hexId);
        writer.WriteInt32(pairs.Count);
        foreach (var (subnet, address) in pairs)
        {
            writer.WriteStringZ(subnet);
            writer.WriteStringZ(address);
        }

        return writer.Written.ToArray();
    }

    /// <summary>The status packet. Each attribute is a type and a value, as <see cref="ServerStatusAttributes"/> names them.</summary>
    public static byte[] ServerStatus(IReadOnlyList<(int Type, int Value)> attributes)
    {
        var writer = new PacketWriter();
        writer.WriteByte(GameLinkOpcodes.ServerStatus);
        writer.WriteInt32(attributes.Count);
        foreach (var (type, value) in attributes)
        {
            writer.WriteInt32(type);
            writer.WriteInt32(value);
        }

        return writer.Written.ToArray();
    }

    /// <summary>The accounts that entered the game on this server.</summary>
    public static byte[] PlayerInGame(IReadOnlyList<string> accounts)
    {
        var writer = new PacketWriter();
        writer.WriteByte(GameLinkOpcodes.PlayerInGame);
        writer.WriteInt16((short)accounts.Count);
        foreach (var account in accounts)
        {
            writer.WriteStringZ(account);
        }

        return writer.Written.ToArray();
    }

    public static byte[] PlayerLogout(string account)
    {
        var writer = new PacketWriter();
        writer.WriteByte(GameLinkOpcodes.PlayerLogout);
        writer.WriteStringZ(account);
        return writer.Written.ToArray();
    }

    /// <summary>The play request. The play pair goes first and the login pair second, as the reference sends them.</summary>
    public static byte[] PlayerAuthRequest(string account, int playOk1, int playOk2, int loginOk1, int loginOk2)
    {
        var writer = new PacketWriter();
        writer.WriteByte(GameLinkOpcodes.PlayerAuthRequest);
        writer.WriteStringZ(account);
        writer.WriteInt32(playOk1);
        writer.WriteInt32(playOk2);
        writer.WriteInt32(loginOk1);
        writer.WriteInt32(loginOk2);
        return writer.Written.ToArray();
    }

    /// <summary>The reply to a request for an account's characters. Until the character store exists the reply is empty.</summary>
    public static byte[] ReplyCharacters(string account)
    {
        var writer = new PacketWriter();
        writer.WriteByte(GameLinkOpcodes.ReplyCharacters);
        writer.WriteStringZ(account);
        writer.WriteByte(0);
        writer.WriteByte(0);
        return writer.Written.ToArray();
    }

    /// <summary>
    /// The temporary ban of an account and an address until an absolute time, as the reference's <c>TempBan</c> sends it. The login half stores the time
    /// in <c>account_data</c> and bans the address.
    /// </summary>
    public static byte[] TempBan(string account, string address, long untilMilliseconds)
    {
        var writer = new PacketWriter();
        writer.WriteByte(GameLinkOpcodes.TempBan);
        writer.WriteStringZ(account);
        writer.WriteStringZ(address);
        writer.WriteInt64(untilMilliseconds);
        writer.WriteByte(0);
        return writer.Written.ToArray();
    }

}
