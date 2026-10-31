// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/network/serverpackets/{Init,GGAuth,LoginFail,AccountKicked,LoginOk,ServerList,PlayFail,PlayOk}.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net;
using L2.LoginServer.Login;
using L2.Network.Packets;
using L2.Network.Transport;

namespace L2.LoginServer.Clients;

/// <summary>The reasons of <c>LoginFail</c> and <c>PlayFail</c>. The values are the reference's codes.</summary>
public enum LoginFailReason : byte
{
    SystemErrorLoginLater = 0x01,
    UserOrPassWrong = 0x02,
    AccessFailedTryAgainLater = 0x04,
    AccountInUse = 0x07,
    ServerOverloaded = 0x0F,
    SystemError = 0x14,
    AccessFailed = 0x15,
    RestrictedIp = 0x16,
}

/// <summary>The reasons of <c>AccountKicked</c>.</summary>
public enum AccountKickedReason : int
{
    DataStealer = 0x01,
    GenericViolation = 0x08,
    SevenDaysSuspended = 0x10,
    PermanentlyBanned = 0x20,
}

/// <summary>The opcodes the login server sends.</summary>
internal static class ServerOpcodes
{
    public const byte Init = 0x00;
    public const byte LoginFail = 0x01;
    public const byte AccountKicked = 0x02;
    public const byte LoginOk = 0x03;
    public const byte ServerList = 0x04;
    public const byte PlayFail = 0x06;
    public const byte PlayOk = 0x07;
    public const byte GgAuth = 0x0B;
}

/// <summary>
/// The first packet of a connection, 170 bytes before encryption. The Blowfish key is the connection's session key, which the
/// client uses from its second packet on. The constants are the reference's; the client checks them.
/// </summary>
internal sealed class InitPacket(int sessionId, byte[] scrambledModulus, byte[] blowfishKey) : WritablePacket<LoginClient>
{
    private const int ProtocolRevision = 0x0000C621;

    protected override bool Write(LoginClient client, PacketWriter writer)
    {
        writer.WriteByte(ServerOpcodes.Init);
        writer.WriteInt32(sessionId);
        writer.WriteInt32(ProtocolRevision);
        writer.WriteBytes(scrambledModulus);
        writer.WriteInt32(unchecked((int)0x29DD954E));
        writer.WriteInt32(unchecked((int)0x77C39CFC));
        writer.WriteInt32(unchecked((int)0x97ADB620));
        writer.WriteInt32(unchecked((int)0x07BDE0F7));
        writer.WriteBytes(blowfishKey);
        writer.WriteByte(0);
        return true;
    }
}

/// <summary>The reply to the client's game guard check. It echoes the session id and carries four zero words.</summary>
internal sealed class GgAuthPacket(int response) : WritablePacket<LoginClient>
{
    protected override bool Write(LoginClient client, PacketWriter writer)
    {
        writer.WriteByte(ServerOpcodes.GgAuth);
        writer.WriteInt32(response);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        return true;
    }
}

internal sealed class LoginFailPacket(LoginFailReason reason) : WritablePacket<LoginClient>
{
    protected override bool Write(LoginClient client, PacketWriter writer)
    {
        writer.WriteByte(ServerOpcodes.LoginFail);
        writer.WriteByte((byte)reason);
        return true;
    }
}

internal sealed class AccountKickedPacket(AccountKickedReason reason) : WritablePacket<LoginClient>
{
    protected override bool Write(LoginClient client, PacketWriter writer)
    {
        writer.WriteByte(ServerOpcodes.AccountKicked);
        writer.WriteInt32((int)reason);
        return true;
    }
}

/// <summary>The login reply. The four pair words are the reference's; the constants between them are the client's.</summary>
internal sealed class LoginOkPacket(int loginOk1, int loginOk2) : WritablePacket<LoginClient>
{
    private const int ReservedValue = 0x000003EA;

    protected override bool Write(LoginClient client, PacketWriter writer)
    {
        writer.WriteByte(ServerOpcodes.LoginOk);
        writer.WriteInt32(loginOk1);
        writer.WriteInt32(loginOk2);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(ReservedValue);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteBytes(new byte[16]);
        return true;
    }
}

internal sealed class PlayFailPacket(LoginFailReason reason) : WritablePacket<LoginClient>
{
    protected override bool Write(LoginClient client, PacketWriter writer)
    {
        writer.WriteByte(ServerOpcodes.PlayFail);
        writer.WriteByte((byte)reason);
        return true;
    }
}

internal sealed class PlayOkPacket(int playOk1, int playOk2) : WritablePacket<LoginClient>
{
    protected override bool Write(LoginClient client, PacketWriter writer)
    {
        writer.WriteByte(ServerOpcodes.PlayOk);
        writer.WriteInt32(playOk1);
        writer.WriteInt32(playOk2);
        return true;
    }
}

/// <summary>
/// The server list: the servers the client may see, the account's last server, and the characters per server. The address is written
/// as four bytes, the port as a word, and the deletion times as seconds left.
/// </summary>
internal sealed class ServerListPacket(ServerListData data) : WritablePacket<LoginClient>
{
    protected override bool Write(LoginClient client, PacketWriter writer)
    {
        writer.WriteByte(ServerOpcodes.ServerList);
        writer.WriteByte((byte)data.Servers.Count);
        writer.WriteByte((byte)data.LastServer);
        foreach (var item in data.Servers)
        {
            var entry = item.Entry;
            var address = IPAddress.TryParse(entry.Address, out var parsed) ? parsed : IPAddress.Loopback;
            writer.WriteByte((byte)entry.Id);
            writer.WriteBytes(address.GetAddressBytes());
            writer.WriteInt32(entry.Port);
            writer.WriteByte((byte)entry.AgeLimit);
            writer.WriteByte(1);
            writer.WriteInt16((short)entry.CurrentPlayers);
            writer.WriteInt16((short)entry.MaxPlayers);
            writer.WriteByte((byte)(item.Up ? 1 : 0));
            writer.WriteInt32(entry.ServerType);
            writer.WriteByte((byte)(entry.Brackets ? 1 : 0));
        }

        writer.WriteInt16(0);
        writer.WriteByte((byte)data.Characters.Count);
        foreach (var characters in data.Characters)
        {
            writer.WriteByte((byte)characters.ServerId);
            writer.WriteByte((byte)characters.Summary.Count);
            writer.WriteByte((byte)characters.Summary.DeleteTimes.Count);
            foreach (var deleteTime in characters.Summary.DeleteTimes)
            {
                writer.WriteInt32((int)((deleteTime - data.NowMilliseconds) / 1000));
            }
        }

        return true;
    }
}
