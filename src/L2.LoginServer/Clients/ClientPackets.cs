// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/network/clientpackets/{AuthGameGuard,RequestAuthLogin,RequestServerList,RequestServerLogin}.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Text;
using L2.LoginServer.Accounts;
using L2.LoginServer.Login;
using L2.LoginServer.Session;
using L2.Network.Packets;
using L2.Network.Transport;

namespace L2.LoginServer.Clients;

/// <summary>The opcodes the client sends to the login server.</summary>
internal static class ClientOpcodes
{
    public const byte AuthGameGuard = 0x07;
    public const byte RequestAuthLogin = 0x00;
    public const byte RequestServerList = 0x05;
    public const byte RequestServerLogin = 0x02;
}

/// <summary>The session id the client echoes back. A wrong one is refused.</summary>
internal sealed class AuthGameGuardPacket : ReadablePacket<LoginClient>
{
    private const int ReservedLength = 16;
    private int _sessionId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int) + ReservedLength)
        {
            return false;
        }

        _sessionId = reader.ReadInt32();
        return true;
    }

    public override void Run()
    {
        if (Owner.State != LoginClientState.Connected)
        {
            return;
        }

        if (_sessionId != Owner.SessionId)
        {
            Owner.Close(new LoginFailPacket(LoginFailReason.AccessFailed));
            return;
        }

        Owner.State = LoginClientState.AuthedGg;
        Owner.WritePacket(new GgAuthPacket(_sessionId));
    }
}

/// <summary>
/// The login and password, each in an RSA block of the connection's key pair. The old format has one block, with the login at
/// offset 0x5E and the password at 0x6C. The new format has two, with the login split across both and the password at 0xDC.
/// </summary>
internal sealed class RequestAuthLoginPacket(int blockCount) : ReadablePacket<LoginClient>
{
    private const int BlockLength = 128;
    private readonly byte[] _blocks = new byte[blockCount * BlockLength];

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < _blocks.Length)
        {
            return false;
        }

        reader.ReadBytes(_blocks.Length).CopyTo(_blocks);
        return true;
    }

    public override void Run()
    {
        if (Owner.State != LoginClientState.AuthedGg)
        {
            return;
        }

        var plain = new byte[_blocks.Length];
        try
        {
            for (var block = 0; block < blockCount; block++)
            {
                Owner.KeyPair.DecryptNoPadding(_blocks.AsSpan(block * BlockLength, BlockLength)).CopyTo(plain.AsSpan(block * BlockLength));
            }
        }
        catch (ArgumentException)
        {
            Owner.Close(new LoginFailPacket(LoginFailReason.SystemErrorLoginLater));
            return;
        }

        var (login, password) = blockCount == 2 ? ReadNewFormat(plain) : ReadOldFormat(plain);
        var result = Owner.Controller
            .AuthenticateAsync(Owner, login, password, Owner.Address, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        switch (result.Outcome)
        {
            case AuthOutcome.Success:
                var session = result.Session!.Value;
                Owner.Authenticate(result.Account!, session);
                if (Owner.Controller.ShowLicence)
                {
                    Owner.WritePacket(new LoginOkPacket(session.LoginOk1, session.LoginOk2));
                }
                else
                {
                    Owner.SendServerList();
                }

                break;
            case AuthOutcome.InvalidPassword:
                Owner.WritePacket(new LoginFailPacket(LoginFailReason.UserOrPassWrong));
                break;
            case AuthOutcome.Banned:
                Owner.Close(new AccountKickedPacket(AccountKickedReason.PermanentlyBanned));
                break;
            case AuthOutcome.RestrictedIp:
                Owner.WritePacket(new LoginFailPacket(LoginFailReason.RestrictedIp));
                break;
            case AuthOutcome.AlreadyOnGameServer:
            case AuthOutcome.AlreadyOnLoginServer:
                Owner.WritePacket(new LoginFailPacket(LoginFailReason.AccountInUse));
                break;
        }
    }

    private static (string Login, string Password) ReadOldFormat(byte[] plain) =>
        (JavaTrim(Read(plain, 0x5E, 14)), JavaTrim(Read(plain, 0x6C, 16)));

    private static (string Login, string Password) ReadNewFormat(byte[] plain) =>
        (JavaTrim(Read(plain, 0x4E, 50)) + JavaTrim(Read(plain, 0xCE, 14)), JavaTrim(Read(plain, 0xDC, 16)));

    private static string Read(byte[] plain, int offset, int count) => Encoding.UTF8.GetString(plain, offset, count);

    /// <summary>
    /// Java's <c>String.trim</c>: every leading and trailing character up to and including the space is removed. That includes the
    /// NUL bytes that pad the fixed-width fields. <c>string.Trim</c> does not remove NUL, so it is not used.
    /// </summary>
    private static string JavaTrim(string text)
    {
        var start = 0;
        var end = text.Length;
        while (start < end && text[start] <= ' ')
        {
            start++;
        }

        while (end > start && text[end - 1] <= ' ')
        {
            end--;
        }

        return text[start..end];
    }
}

/// <summary>The server list request. The client must present the login pair it was given.</summary>
internal sealed class RequestServerListPacket : ReadablePacket<LoginClient>
{
    private int _loginOk1;
    private int _loginOk2;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int) * 2)
        {
            return false;
        }

        _loginOk1 = reader.ReadInt32();
        _loginOk2 = reader.ReadInt32();
        return true;
    }

    public override void Run()
    {
        if (Owner.State != LoginClientState.AuthedLogin || Owner.Session is not { } session)
        {
            return;
        }

        if (!session.HasLoginPair(_loginOk1, _loginOk2))
        {
            Owner.WritePacket(new LoginFailPacket(LoginFailReason.AccessFailed));
            return;
        }

        Owner.SendServerList();
    }
}

/// <summary>The request to play on one server. A refusal ends the connection, as the reference does.</summary>
internal sealed class RequestServerLoginPacket : ReadablePacket<LoginClient>
{
    private int _loginOk1;
    private int _loginOk2;
    private int _serverId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int) * 2 + sizeof(byte))
        {
            return false;
        }

        _loginOk1 = reader.ReadInt32();
        _loginOk2 = reader.ReadInt32();
        _serverId = reader.ReadByte();
        return true;
    }

    public override void Run()
    {
        if (Owner.State != LoginClientState.AuthedLogin || Owner.Session is not { } session || Owner.Account is not { } login)
        {
            return;
        }

        // ShowLicence decides whether the login pair is part of the check; the reference reads the flag the same way.
        if (Owner.Controller.ShowLicence && !session.HasLoginPair(_loginOk1, _loginOk2))
        {
            Owner.WritePacket(new LoginFailPacket(LoginFailReason.AccessFailed));
            return;
        }

        var play = Owner.Controller.RequestPlayAsync(login, _serverId, CancellationToken.None).GetAwaiter().GetResult();
        if (play is not { } playKey)
        {
            Owner.Close(new PlayFailPacket(LoginFailReason.ServerOverloaded));
            return;
        }

        Owner.WritePacket(new PlayOkPacket(playKey.PlayOk1, playKey.PlayOk2));
    }
}
