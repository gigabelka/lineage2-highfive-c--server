// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/GameServerThread.java and java/org/l2jmobius/loginserver/network/GameServerPacketHandler.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net;
using System.Threading.Channels;
using L2.Commons.Crypto;
using L2.Commons.Ids;
using L2.LoginServer.Accounts;
using L2.LoginServer.Config;
using L2.LoginServer.GameServers;
using L2.LoginServer.Login;
using L2.LoginServer.Security;
using L2.Network.Link;
using Microsoft.Extensions.Logging;

namespace L2.LoginServer.Link;

/// <summary>
/// One connection from a game server. The session runs the handshake (the login half's key, the RSA exchange that gives the link
/// its session key, the registration) and then the runtime packets. Packets are written by a single loop, so the controller can
/// send from any thread without interleaving frames.
/// </summary>
public sealed class GameLinkSession
{
    private readonly Stream _stream;
    private readonly ScrambledRsaKeyPair _keyPair;
    private readonly LinkCodec _codec = new();
    private readonly Channel<byte[]> _outbound = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });
    private readonly LoginServerConfig _config;
    private readonly LoginController _controller;
    private readonly GameServerRegistry _servers;
    private readonly IAccountStore _accounts;
    private readonly IGameServerStore _store;
    private readonly BannedIpList _bans;
    private readonly ILogger _logger;
    private GameServerInfo? _server;
    private LinkState _state = LinkState.Connected;

    public GameLinkSession(
        Stream stream,
        ScrambledRsaKeyPair keyPair,
        LoginServerConfig config,
        LoginController controller,
        GameServerRegistry servers,
        IAccountStore accounts,
        IGameServerStore store,
        BannedIpList bans,
        ILogger logger)
    {
        _stream = stream;
        _keyPair = keyPair;
        _config = config;
        _controller = controller;
        _servers = servers;
        _accounts = accounts;
        _store = store;
        _bans = bans;
        _logger = logger;
    }

    /// <summary>The lifecycle of one link. Each state accepts only the packets the reference accepts in it.</summary>
    private enum LinkState
    {
        Connected,
        KeyExchanged,
        Authenticated,
    }

    /// <summary>Asks the game server to kick an account that is already in the game. Does nothing when the link is closed.</summary>
    public void SendKick(string login) => Enqueue(LoginServerPacketWriter.KickPlayer(login));

    /// <summary>Asks the game server for the characters of an account. The reply fills the server list.</summary>
    public void SendRequestCharacters(string login) => Enqueue(LoginServerPacketWriter.RequestCharacters(login));

    /// <summary>
    /// Runs the link until it closes. The handshake frames are written directly, because the key changes between them; after
    /// <c>InitLS</c> the writer loop takes over, and by then every frame it encodes uses the key of the current state.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Task? writing = null;
        try
        {
            await WriteFrameAsync(LoginServerPacketWriter.InitLs(_keyPair.Modulus), cancellationToken);
            writing = WriteLoopAsync(cancellationToken);

            while (true)
            {
                var body = await _codec.ReadBodyAsync(_stream, cancellationToken);
                if (body is null)
                {
                    break;
                }

                await HandleAsync(body, cancellationToken);
            }
        }
        catch (LinkRejectedException rejected)
        {
            _logger.LogWarning("A game server link was refused: {Reason}.", rejected.Reason);
            Enqueue(LoginServerPacketWriter.LoginServerFail(rejected.Reason));
        }
        catch (LinkProtocolException exception)
        {
            _logger.LogWarning("A game server link broke the protocol and is closed: {Message}", exception.Message);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException)
        {
            _logger.LogDebug(exception, "A game server link ended.");
        }
        finally
        {
            if (_server is not null)
            {
                _servers.Detach(_server, this);
                _logger.LogInformation("Game server {Id} disconnected.", _server.Id);
            }

            _outbound.Writer.TryComplete();
            if (writing is not null)
            {
                await writing;
            }

            _stream.Dispose();
        }
    }

    private async Task HandleAsync(byte[] body, CancellationToken cancellationToken)
    {
        var reader = new L2.Network.Packets.PacketReader(body);
        var opcode = reader.ReadByte();
        var message = GameServerPacketParser.Parse(opcode, ref reader);
        if (message is null)
        {
            throw new LinkRejectedException(LoginServerFailReason.NotAuthed);
        }

        switch (_state, message)
        {
            case (LinkState.Connected, BlowFishKeyMessage key):
                ReceiveKey(key);
                return;
            case (LinkState.KeyExchanged, GameServerAuthMessage auth):
                await AuthenticateAsync(auth, cancellationToken);
                return;
            case (LinkState.Authenticated, _):
                await HandleRuntimeAsync(message, cancellationToken);
                return;
            default:
                throw new LinkRejectedException(LoginServerFailReason.NotAuthed);
        }
    }

    /// <summary>
    /// Decrypts the link key with the connection's RSA pair. The key is 40 bytes with no leading zero, and the RSA output is padded
    /// with zeros to the modulus length, so the zeros in front are removed before the key is taken.
    /// </summary>
    private void ReceiveKey(BlowFishKeyMessage message)
    {
        byte[] decrypted;
        try
        {
            decrypted = _keyPair.DecryptNoPadding(message.EncryptedKey);
        }
        catch (ArgumentException)
        {
            throw new LinkProtocolException("The link key is not an RSA block of the right size.");
        }

        var start = 0;
        while (start < decrypted.Length && decrypted[start] == 0)
        {
            start++;
        }

        if (start == decrypted.Length)
        {
            throw new LinkProtocolException("The link key is empty.");
        }

        _codec.SwitchKey(decrypted.AsSpan(start));
        _state = LinkState.KeyExchanged;
    }

    /// <summary>The registration. Refusals are reported to the game server by the caller, which closes the link.</summary>
    private async Task AuthenticateAsync(GameServerAuthMessage message, CancellationToken cancellationToken)
    {
        var result = _servers.Register(message.DesiredId, message.HexId, _config.AcceptNewGameServer, message.AcceptAlternateId);
        if (result.Info is not { } info)
        {
            throw new LinkRejectedException(result.Refusal!.Value);
        }

        var hosts = ParseHosts(message.Pairs);
        if (result.IsNew)
        {
            var anyAddress = hosts.Where(host => host.Subnet.Contains(IPAddress.Any)).Select(host => host.Address).FirstOrDefault() ?? string.Empty;
            await _store.InsertAsync(info.Id, HexId.ToHex(info.HexIdBytes), anyAddress, cancellationToken);
        }

        _servers.Attach(info, this, message.Port, message.MaxPlayers, hosts);
        _server = info;
        _state = LinkState.Authenticated;
        _logger.LogInformation("Game server {Id} ({Name}) authenticated on port {Port}.", info.Id, _servers.NameOf(info.Id), message.Port);
        Enqueue(LoginServerPacketWriter.AuthResponse(info.Id, _servers.NameOf(info.Id)));
    }

    private static List<HostEntry> ParseHosts(IReadOnlyList<(string Subnet, string Address)> pairs)
    {
        var hosts = new List<HostEntry>(pairs.Count);
        foreach (var (subnet, address) in pairs)
        {
            try
            {
                hosts.Add(new HostEntry(Subnet.Parse(subnet), address));
            }
            catch (FormatException)
            {
                // A subnet that does not parse is ignored; the rest of the table still applies.
            }
        }

        return hosts;
    }

    private async Task HandleRuntimeAsync(object message, CancellationToken cancellationToken)
    {
        var server = _server!;
        switch (message)
        {
            case PlayerInGameMessage inGame:
                _servers.AddPlayers(server, inGame.Accounts);
                foreach (var account in inGame.Accounts)
                {
                    _controller.RemoveSession(account);
                }

                break;
            case PlayerLogoutMessage logout:
                _servers.RemovePlayer(server, logout.Account);
                _controller.RemoveSession(logout.Account);
                break;
            case ChangeAccessLevelMessage level:
                await _accounts.SetAccessLevelAsync(level.Account, level.Level, cancellationToken);
                break;
            case PlayerAuthRequestMessage play:
                Enqueue(LoginServerPacketWriter.PlayerAuthResponse(play.Account, _controller.AuthorizePlay(play.Account, play.Presented)));
                break;
            case ServerStatusMessage status:
                _servers.ApplyStatus(server, status.Attributes);
                break;
            case PlayerTracertMessage tracert:
                await _accounts.SetTracertAsync(tracert.Account, tracert.Address, tracert.Hops, cancellationToken);
                break;
            case ReplyCharactersMessage characters:
                _controller.SetCharacters(characters.Account, server.Id, new CharacterSummary(characters.Count, characters.DeleteTimes));
                break;
            case RequestTempBanMessage ban:
                await _accounts.SetTemporaryBanAsync(ban.Account, ban.BanTime, cancellationToken);
                if (IPAddress.TryParse(ban.Address, out var address))
                {
                    _bans.BanUntil(address, DateTimeOffset.FromUnixTimeMilliseconds(ban.BanTime));
                }

                break;
            case ChangePasswordMessage change:
                var answer = await ChangePasswordAsync(change, cancellationToken);
                Enqueue(LoginServerPacketWriter.ChangePasswordResponse(change.Character, answer));
                break;
            case IgnoredMessage:
                break;
        }
    }

    /// <summary>
    /// Checks the current password and replaces it. The messages are the reference's, and the statement that changes the row is
    /// conditional on the current hash, so a concurrent change is not overwritten.
    /// </summary>
    private async Task<string> ChangePasswordAsync(ChangePasswordMessage change, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(change.CurrentPassword) || string.IsNullOrEmpty(change.NewPassword))
        {
            return "Invalid password data! Try again.";
        }

        var login = change.Account.ToLowerInvariant();
        var account = await _accounts.FindAsync(login, cancellationToken);
        if (account is null)
        {
            return "The password change was unsuccessful!";
        }

        if (!L2.Commons.Crypto.PasswordHasher.Verify(change.CurrentPassword, account.PasswordHash))
        {
            return "The typed current password doesn't match with your current one.";
        }

        var changed = await _accounts.ChangePasswordAsync(
            login,
            account.PasswordHash,
            L2.Commons.Crypto.PasswordHasher.Hash(change.NewPassword),
            cancellationToken);
        return changed ? "You have successfully changed your password!" : "The password change was unsuccessful!";
    }

    private void Enqueue(byte[] payload) => _outbound.Writer.TryWrite(payload);

    private async Task WriteFrameAsync(byte[] payload, CancellationToken cancellationToken)
    {
        var frame = _codec.Encode(payload);
        await _stream.WriteAsync(frame, cancellationToken);
    }

    private async Task WriteLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var payload in _outbound.Reader.ReadAllAsync(cancellationToken))
            {
                await WriteFrameAsync(payload, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException)
        {
            _logger.LogDebug(exception, "The game server link stopped writing.");
        }
    }
}
