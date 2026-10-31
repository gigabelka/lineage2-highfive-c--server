// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/network/gameserverpackets/{send,receive}/*.java and java/org/l2jmobius/loginserver/network/GameServerPacketHandler.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Text;
using L2.Network.Link;
using L2.Network.Packets;
using L2.LoginServer.Session;

namespace L2.LoginServer.Link;

/// <summary>The opcodes a game server sends to the login server.</summary>
internal static class GameServerOpcodes
{
    public const byte BlowFishKey = 0x00;
    public const byte GameServerAuth = 0x01;
    public const byte PlayerInGame = 0x02;
    public const byte PlayerLogout = 0x03;
    public const byte ChangeAccessLevel = 0x04;
    public const byte PlayerAuthRequest = 0x05;
    public const byte ServerStatus = 0x06;
    public const byte PlayerTracert = 0x07;
    public const byte ReplyCharacters = 0x08;
    public const byte SendMail = 0x09;
    public const byte RequestTempBan = 0x0A;
    public const byte ChangePassword = 0x0B;
}

/// <summary>The opcodes the login server sends to a game server.</summary>
internal static class LoginServerOpcodes
{
    public const byte InitLs = 0x00;
    public const byte LoginServerFail = 0x01;
    public const byte AuthResponse = 0x02;
    public const byte PlayerAuthResponse = 0x03;
    public const byte KickPlayer = 0x04;
    public const byte RequestCharacters = 0x05;
    public const byte ChangePasswordResponse = 0x06;
}

/// <summary>A link packet that is refused for a reason the login half reports before it closes the link.</summary>
internal sealed class LinkRejectedException(LoginServerFailReason reason) : Exception($"The link was refused: {reason}.")
{
    public LoginServerFailReason Reason => reason;
}

/// <summary>The packets a game server sends, as they are read from one decrypted frame body.</summary>
internal sealed record BlowFishKeyMessage(byte[] EncryptedKey);

internal sealed record GameServerAuthMessage(
    int DesiredId,
    bool AcceptAlternateId,
    int Port,
    int MaxPlayers,
    byte[] HexId,
    IReadOnlyList<(string Subnet, string Address)> Pairs);

internal sealed record PlayerInGameMessage(IReadOnlyList<string> Accounts);

internal sealed record PlayerLogoutMessage(string Account);

internal sealed record ChangeAccessLevelMessage(int Level, string Account);

internal sealed record PlayerAuthRequestMessage(string Account, SessionKey Presented);

internal sealed record ServerStatusMessage(IReadOnlyList<(int Type, int Value)> Attributes);

internal sealed record PlayerTracertMessage(string Account, string Address, IReadOnlyList<string> Hops);

internal sealed record ReplyCharactersMessage(string Account, int Count, IReadOnlyList<long> DeleteTimes);

internal sealed record RequestTempBanMessage(string Account, string Address, long BanTime);

internal sealed record ChangePasswordMessage(string Account, string Character, string CurrentPassword, string NewPassword);

/// <summary>A packet that is read and dropped. The reference does not implement SendMail on the login half either.</summary>
internal sealed record IgnoredMessage;

/// <summary>Reads the packets a game server sends. Returns <c>null</c> for an opcode the login half does not know.</summary>
internal static class GameServerPacketParser
{
    private const int MaxHexIdLength = 64;
    private const int MaxHostPairs = 32;
    private const int MaxStatusAttributes = 32;

    /// <exception cref="LinkRejectedException">A length is outside the limits of the reference.</exception>
    /// <exception cref="LinkProtocolException">A packet is cut short or has a length that cannot be right.</exception>
    public static object? Parse(byte opcode, ref PacketReader reader)
    {
        return opcode switch
        {
            GameServerOpcodes.BlowFishKey => ParseBlowFishKey(ref reader),
            GameServerOpcodes.GameServerAuth => ParseGameServerAuth(ref reader),
            GameServerOpcodes.PlayerInGame => ParsePlayerInGame(ref reader),
            GameServerOpcodes.PlayerLogout => new PlayerLogoutMessage(reader.ReadStringZ()),
            GameServerOpcodes.ChangeAccessLevel => new ChangeAccessLevelMessage(reader.ReadInt32(), reader.ReadStringZ()),
            GameServerOpcodes.PlayerAuthRequest => ParsePlayerAuthRequest(ref reader),
            GameServerOpcodes.ServerStatus => ParseServerStatus(ref reader),
            GameServerOpcodes.PlayerTracert => ParsePlayerTracert(ref reader),
            GameServerOpcodes.ReplyCharacters => ParseReplyCharacters(ref reader),
            GameServerOpcodes.SendMail => new IgnoredMessage(),
            GameServerOpcodes.RequestTempBan => ParseRequestTempBan(ref reader),
            GameServerOpcodes.ChangePassword => new ChangePasswordMessage(reader.ReadStringZ(), reader.ReadStringZ(), reader.ReadStringZ(), reader.ReadStringZ()),
            _ => null,
        };
    }

    private static BlowFishKeyMessage ParseBlowFishKey(ref PacketReader reader)
    {
        var size = reader.ReadInt32();
        if (size <= 0 || size > reader.Remaining)
        {
            throw new LinkProtocolException($"A key block of {size} bytes does not fit the frame.");
        }

        return new BlowFishKeyMessage(reader.ReadBytes(size).ToArray());
    }

    private static GameServerAuthMessage ParseGameServerAuth(ref PacketReader reader)
    {
        var desiredId = reader.ReadByte();
        var acceptAlternate = reader.ReadByte() != 0;
        reader.ReadByte();
        var port = reader.ReadUInt16();
        var maxPlayers = reader.ReadInt32();

        var hexLength = reader.ReadInt32();
        if (hexLength is < 0 or > MaxHexIdLength)
        {
            throw new LinkRejectedException(LoginServerFailReason.WrongHexId);
        }

        var hexId = reader.ReadBytes(hexLength).ToArray();

        var pairCount = reader.ReadInt32();
        if (pairCount is < 0 or > MaxHostPairs)
        {
            throw new LinkRejectedException(LoginServerFailReason.WrongHexId);
        }

        var pairs = new (string, string)[pairCount];
        for (var index = 0; index < pairCount; index++)
        {
            pairs[index] = (reader.ReadStringZ(), reader.ReadStringZ());
        }

        return new GameServerAuthMessage(desiredId, acceptAlternate, port, maxPlayers, hexId, pairs);
    }

    private static PlayerInGameMessage ParsePlayerInGame(ref PacketReader reader)
    {
        var count = reader.ReadInt16();
        var accounts = new string[count];
        for (var index = 0; index < count; index++)
        {
            accounts[index] = reader.ReadStringZ();
        }

        return new PlayerInGameMessage(accounts);
    }

    private static PlayerAuthRequestMessage ParsePlayerAuthRequest(ref PacketReader reader)
    {
        var account = reader.ReadStringZ();

        // The game server sends the play pair first and the login pair second; the session key takes the login pair first.
        var playOk1 = reader.ReadInt32();
        var playOk2 = reader.ReadInt32();
        var loginOk1 = reader.ReadInt32();
        var loginOk2 = reader.ReadInt32();
        return new PlayerAuthRequestMessage(account, new SessionKey(loginOk1, loginOk2, playOk1, playOk2));
    }

    private static ServerStatusMessage ParseServerStatus(ref PacketReader reader)
    {
        var size = reader.ReadInt32();
        if (size is < 0 or > MaxStatusAttributes)
        {
            throw new LinkProtocolException($"A status packet carries {size} attributes.");
        }

        var attributes = new (int Type, int Value)[size];
        for (var index = 0; index < size; index++)
        {
            attributes[index] = (reader.ReadInt32(), reader.ReadInt32());
        }

        return new ServerStatusMessage(attributes);
    }

    private static PlayerTracertMessage ParsePlayerTracert(ref PacketReader reader) =>
        new(reader.ReadStringZ(), reader.ReadStringZ(), [reader.ReadStringZ(), reader.ReadStringZ(), reader.ReadStringZ(), reader.ReadStringZ()]);

    private static ReplyCharactersMessage ParseReplyCharacters(ref PacketReader reader)
    {
        var account = reader.ReadStringZ();
        var count = reader.ReadByte();
        var deleteCount = reader.ReadByte();
        var deleteTimes = new long[deleteCount];
        for (var index = 0; index < deleteCount; index++)
        {
            deleteTimes[index] = reader.ReadInt64();
        }

        return new ReplyCharactersMessage(account, count, deleteTimes);
    }

    private static RequestTempBanMessage ParseRequestTempBan(ref PacketReader reader)
    {
        var account = reader.ReadStringZ();
        var address = reader.ReadStringZ();
        var banTime = reader.ReadInt64();
        if (reader.ReadByte() != 0)
        {
            reader.ReadStringZ();
        }

        return new RequestTempBanMessage(account, address, banTime);
    }
}

/// <summary>The packets the login half sends to a game server. Each returns the payload, which the link frames and encrypts.</summary>
internal static class LoginServerPacketWriter
{
    /// <summary>The first packet. The modulus is sent as Java writes it: the big-endian bytes with a leading zero when the top bit is set.</summary>
    public static byte[] InitLs(ReadOnlySpan<byte> modulus)
    {
        var javaModulus = new System.Numerics.BigInteger(modulus, isUnsigned: true, isBigEndian: true).ToByteArray(isUnsigned: false, isBigEndian: true);
        var writer = new PacketWriter();
        writer.WriteByte(LoginServerOpcodes.InitLs);
        writer.WriteInt32(LinkProtocol.Revision);
        writer.WriteInt32(javaModulus.Length);
        writer.WriteBytes(javaModulus);
        return writer.Written.ToArray();
    }

    public static byte[] LoginServerFail(LoginServerFailReason reason)
    {
        var writer = new PacketWriter();
        writer.WriteByte(LoginServerOpcodes.LoginServerFail);
        writer.WriteByte((byte)reason);
        return writer.Written.ToArray();
    }

    public static byte[] AuthResponse(int serverId, string name)
    {
        var writer = new PacketWriter();
        writer.WriteByte(LoginServerOpcodes.AuthResponse);
        writer.WriteByte((byte)serverId);
        writer.WriteStringZ(name);
        return writer.Written.ToArray();
    }

    public static byte[] PlayerAuthResponse(string account, bool accepted)
    {
        var writer = new PacketWriter();
        writer.WriteByte(LoginServerOpcodes.PlayerAuthResponse);
        writer.WriteStringZ(account);
        writer.WriteByte((byte)(accepted ? 1 : 0));
        return writer.Written.ToArray();
    }

    public static byte[] KickPlayer(string account)
    {
        var writer = new PacketWriter();
        writer.WriteByte(LoginServerOpcodes.KickPlayer);
        writer.WriteStringZ(account);
        return writer.Written.ToArray();
    }

    public static byte[] RequestCharacters(string account)
    {
        var writer = new PacketWriter();
        writer.WriteByte(LoginServerOpcodes.RequestCharacters);
        writer.WriteStringZ(account);
        return writer.Written.ToArray();
    }

    public static byte[] ChangePasswordResponse(string character, string message)
    {
        var writer = new PacketWriter();
        writer.WriteByte(LoginServerOpcodes.ChangePasswordResponse);
        writer.WriteStringZ(character);
        writer.WriteStringZ(message);
        return writer.Written.ToArray();
    }
}
