// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/network/LoginClient.java and LoginPacketHandler.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using L2.Commons.Crypto;
using L2.LoginServer.Accounts;
using L2.LoginServer.Login;
using L2.LoginServer.Session;
using L2.Network.Config;
using L2.Network.Crypto;
using L2.Network.Packets;
using L2.Network.Transport;
using Microsoft.Extensions.Logging;

namespace L2.LoginServer.Clients;

/// <summary>The stages a login client passes through, in order.</summary>
public enum LoginClientState
{
    Connected,
    AuthedGg,
    AuthedLogin,
}

/// <summary>
/// One client connection of the login server. Its first packet is the <c>Init</c> that carries the session id, the scrambled
/// RSA modulus and the Blowfish key of the connection. The packets it may send depend on its stage, and a packet that comes too
/// early is ignored, as in the reference.
/// </summary>
public sealed class LoginClient : Client<LoginClient>
{
    private readonly LoginController _controller;
    private readonly ScrambledRsaKeyPair _keyPair;
    private readonly byte[] _blowfishKey;

    public LoginClient(
        Socket socket,
        NetworkConfig config,
        PacketExecutor executor,
        ILogger logger,
        LoginController controller,
        RsaKeyPool keys,
        SessionKeyPool sessionKeys)
        : base(socket, config, executor, logger)
    {
        _controller = controller;
        _keyPair = keys.Pick();
        SessionId = RandomNumberGenerator.GetInt32(int.MinValue, int.MaxValue);
        _blowfishKey = sessionKeys.NextKey();
        Cipher = new LoginCipher(_blowfishKey);
    }

    internal int SessionId { get; }

    internal LoginClientState State { get; set; } = LoginClientState.Connected;

    /// <summary>The login of the account this client authenticated as, in lower case.</summary>
    internal string? Account { get; private set; }

    /// <summary>The session key issued to this client. Set when the client authenticates.</summary>
    internal SessionKey? Session { get; private set; }

    internal LoginController Controller => _controller;

    internal ScrambledRsaKeyPair KeyPair => _keyPair;

    /// <summary>The peer address as an IPv4 address, or <see cref="IPAddress.None"/> when the platform reports none.</summary>
    internal IPAddress Address => RemoteEndPoint?.Address.MapToIPv4() ?? IPAddress.None;

    /// <summary>Records a successful login.</summary>
    internal void Authenticate(AccountRecord account, SessionKey session)
    {
        Account = account.Login;
        Session = session;
        State = LoginClientState.AuthedLogin;
    }

    /// <summary>Sends the server list for the account. The list is built from the state at the moment of the call.</summary>
    internal void SendServerList()
    {
        var account = Account;
        if (account is null)
        {
            return;
        }

        var accessLevel = _controller.FindSession(account)?.AccessLevel ?? 0;
        var lastServer = _controller.FindSession(account)?.LastServer ?? 1;
        WritePacket(new ServerListPacket(_controller.BuildServerList(account, accessLevel, lastServer, Address)));
    }

    /// <summary>Sends a <c>LoginFail</c> without closing the connection, which is how the reference refuses a login.</summary>
    internal void Kick(LoginFailReason reason) => WritePacket(new LoginFailPacket(reason));

    /// <summary>
    /// A banned address is disconnected before <c>Init</c> is sent. Sending anything first would use up the static phase of the
    /// login cipher, which the reference does and this port does not.
    /// </summary>
    protected override void OnConnected()
    {
        if (_controller.IsAddressBanned(Address))
        {
            Disconnect();
            return;
        }

        WritePacket(new InitPacket(SessionId, _keyPair.ScrambledModulus, _blowfishKey));
    }

    protected override void OnDisconnected() => _controller.OnClientDisconnected(this);

    protected override ReadablePacket<LoginClient>? ParsePacket(ref PacketReader reader)
    {
        var opcode = reader.ReadByte();
        return opcode switch
        {
            ClientOpcodes.AuthGameGuard => new AuthGameGuardPacket(),

            // The new login format carries two RSA blocks, which is 256 bytes after the opcode; the old one carries one.
            ClientOpcodes.RequestAuthLogin => new RequestAuthLoginPacket(reader.Remaining >= 256 ? 2 : 1),
            ClientOpcodes.RequestServerList => new RequestServerListPacket(),
            ClientOpcodes.RequestServerLogin => new RequestServerLoginPacket(),
            _ => null,
        };
    }
}
