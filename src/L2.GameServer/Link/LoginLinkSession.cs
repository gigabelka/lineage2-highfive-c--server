#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/LoginServerThread.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Security.Cryptography;
using System.Threading.Channels;
using L2.Commons.Crypto;
using L2.Commons.Ids;
using L2.Network.Link;
using L2.Network.Packets;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Link;

/// <summary>
/// One connection to the login half. It runs the handshake: the login half's <c>InitLS</c>, the link key sent back as an RSA
/// block under the login half's modulus, the registration, and the reply. After that it reads the packets the login half sends
/// and writes the ones the game sends. The reference's <c>LoginServerThread</c> does the same steps in one thread.
/// </summary>
public sealed class LoginLinkSession
{
    private readonly Stream _stream;
    private readonly GameLinkConfig _config;
    private readonly string _hexId;
    private readonly int _requestServerId;
    private readonly ILogger _logger;
    private readonly Action<string, bool> _onPlayerAuthResponse;
    private readonly Action<string> _onKick;
    private readonly LinkCodec _codec = new();
    private readonly Channel<byte[]> _outbound = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });
    private volatile bool _authenticated;

    public LoginLinkSession(
        Stream stream,
        GameLinkConfig config,
        string hexId,
        int requestServerId,
        ILogger logger,
        Action<string, bool> onPlayerAuthResponse,
        Action<string> onKick)
    {
        _stream = stream;
        _config = config;
        _hexId = hexId;
        _requestServerId = requestServerId;
        _logger = logger;
        _onPlayerAuthResponse = onPlayerAuthResponse;
        _onKick = onKick;
    }

    /// <summary>Whether the registration has been accepted and the link is up.</summary>
    public bool IsAuthenticated => _authenticated;

    /// <summary>The id the login half assigned in its reply, once the registration was accepted.</summary>
    public int? AssignedServerId { get; private set; }

    /// <summary>Queues a payload for the login half. Returns <c>false</c> when the link is not up.</summary>
    public bool Send(byte[] payload)
    {
        if (!_authenticated)
        {
            return false;
        }

        return _outbound.Writer.TryWrite(payload);
    }

    /// <summary>Runs the link until it closes. Returns whether the registration was accepted at any point.</summary>
    public async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        var registered = false;
        Task? writing = null;
        try
        {
            var initLs = await ReadBodyAsync(cancellationToken);
            var modulus = ReadInitLs(initLs);

            var key = CreateKey();
            await WriteNowAsync(GameLinkPacketWriter.BlowFishKey(RawRsa.EncryptNoPadding(modulus, key)), cancellationToken);
            _codec.SwitchKey(key);

            await WriteNowAsync(
                GameLinkPacketWriter.GameServerAuth(
                    _requestServerId,
                    _config.AcceptAlternateId,
                    _config.ServerPort,
                    _config.MaxPlayers,
                    HexId.FromHex(_hexId),
                    _config.Addresses),
                cancellationToken);

            var serverId = ReadAuthResponse(await ReadBodyAsync(cancellationToken));
            HexIdFile.SaveIfMissing(_config.HexIdPath, _hexId, serverId);
            AssignedServerId = serverId;
            _logger.LogInformation("Registered with the login server as game server {Id}.", serverId);

            writing = WriteLoopAsync(cancellationToken);
            _authenticated = true;
            registered = true;
            Enqueue(GameLinkPacketWriter.ServerStatus(StatusAttributes()));

            while (true)
            {
                var body = await _codec.ReadBodyAsync(_stream, cancellationToken);
                if (body is null)
                {
                    break;
                }

                HandleIncoming(body);
            }
        }
        catch (OperationCanceledException)
        {
            // The host is stopping; the link ends with it and that is not a fault.
            _logger.LogDebug("The login server link was stopped.");
        }
        catch (Exception exception) when (exception is IOException or LinkProtocolException or ObjectDisposedException)
        {
            _logger.LogWarning("The login server link ended: {Message}", exception.Message);
        }
        finally
        {
            _authenticated = false;
            _outbound.Writer.TryComplete();
            if (writing is not null)
            {
                await writing;
            }
        }

        return registered;
    }

    /// <summary>The first packet: the opcode, the revision, and the login half's modulus with its length.</summary>
    private static byte[] ReadInitLs(byte[] body)
    {
        var reader = new PacketReader(body);
        var opcode = reader.ReadByte();
        if (opcode != GameLinkIncomingOpcodes.InitLs)
        {
            throw new LinkProtocolException($"The first packet was opcode {opcode}, not InitLS.");
        }

        var revision = reader.ReadInt32();
        if (revision != LinkProtocol.Revision)
        {
            throw new LinkProtocolException($"The login server speaks revision {revision:X4}, not {LinkProtocol.Revision:X4}.");
        }

        var size = reader.ReadInt32();
        if (size <= 0 || size > reader.Remaining)
        {
            throw new LinkProtocolException($"The modulus length {size} does not fit the frame.");
        }

        return reader.ReadBytes(size).ToArray();
    }

    /// <summary>The reply to the registration. A refusal is reported as the reason the login half gives.</summary>
    private static int ReadAuthResponse(byte[] body)
    {
        var reader = new PacketReader(body);
        var opcode = reader.ReadByte();
        if (opcode == GameLinkIncomingOpcodes.LoginServerFail)
        {
            var reason = (LoginServerFailReason)reader.ReadByte();
            throw new LinkProtocolException($"The login server refused the registration: {reason}.");
        }

        if (opcode != GameLinkIncomingOpcodes.AuthResponse)
        {
            throw new LinkProtocolException($"The registration reply was opcode {opcode}, not AuthResponse.");
        }

        return reader.ReadByte();
    }

    /// <summary>The attributes of the first status packet. A server in GM-only mode reports it as such.</summary>
    private IReadOnlyList<(int Type, int Value)> StatusAttributes() =>
    [
        (ServerStatusAttributes.Status, _config.GmOnly ? 5 : 0),
        (ServerStatusAttributes.Type, _config.ServerListType),
        (ServerStatusAttributes.Brackets, _config.Brackets ? 1 : 0),
        (ServerStatusAttributes.Age, _config.ServerListAge),
    ];

    /// <summary>The packets the login half sends after the registration.</summary>
    private void HandleIncoming(byte[] body)
    {
        var reader = new PacketReader(body);
        var opcode = reader.ReadByte();
        switch (opcode)
        {
            case GameLinkIncomingOpcodes.PlayerAuthResponse:
                var account = reader.ReadStringZ();
                _onPlayerAuthResponse(account, reader.ReadByte() != 0);
                break;
            case GameLinkIncomingOpcodes.KickPlayer:
                _onKick(reader.ReadStringZ());
                break;
            case GameLinkIncomingOpcodes.RequestCharacters:
                Enqueue(GameLinkPacketWriter.ReplyCharacters(reader.ReadStringZ()));
                break;
            case GameLinkIncomingOpcodes.ChangePasswordResponse:
                var character = reader.ReadStringZ();
                _logger.LogInformation("Password change for {Character}: {Message}", character, reader.ReadStringZ());
                break;
            case GameLinkIncomingOpcodes.LoginServerFail:
                throw new LinkProtocolException($"The login server closed the link: {(LoginServerFailReason)reader.ReadByte()}.");
            default:
                _logger.LogDebug("Ignored a login server packet with opcode {Opcode}.", opcode);
                break;
        }
    }

    /// <summary>A link key: forty random bytes, none of them zero, as the reference generates it.</summary>
    private static byte[] CreateKey()
    {
        var key = new byte[40];
        for (var index = 0; index < key.Length; index++)
        {
            key[index] = (byte)RandomNumberGenerator.GetInt32(1, 256);
        }

        return key;
    }

    private async Task<byte[]> ReadBodyAsync(CancellationToken cancellationToken) =>
        await _codec.ReadBodyAsync(_stream, cancellationToken) ?? throw new IOException("The login server closed the link.");

    private async Task WriteNowAsync(byte[] payload, CancellationToken cancellationToken)
    {
        var frame = _codec.Encode(payload);
        await _stream.WriteAsync(frame, cancellationToken);
    }

    private void Enqueue(byte[] payload) => _outbound.Writer.TryWrite(payload);

    private async Task WriteLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var payload in _outbound.Reader.ReadAllAsync(cancellationToken))
            {
                await WriteNowAsync(payload, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException)
        {
            _logger.LogDebug(exception, "The login server link stopped writing.");
        }
    }
}
