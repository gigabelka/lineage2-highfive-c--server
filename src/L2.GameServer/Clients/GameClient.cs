#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/GameClient.java, ConnectionState.java and GamePacketHandler.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net.Sockets;
using System.Security.Cryptography;
using L2.GameServer.Link;
using L2.Network.Config;
using L2.Network.Packets;
using L2.Network.Transport;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>The stages a game client passes through. The reference has six; the port has the two the handshake needs.</summary>
public enum GameClientState
{
    Connected,
    Authenticated,
}

/// <summary>
/// One client connection of the game server. The client sends <c>ProtocolVersion</c> first and <c>AuthLogin</c> second. A packet is dispatched only
/// in the state that allows it, and a packet that is unknown or out of state is logged once and ignored, never answered with a disconnect.
/// </summary>
public sealed class GameClient : Client<GameClient>
{
    private readonly GameClientServices _services;
    private volatile GameClientState _state = GameClientState.Connected;

    public GameClient(Socket socket, NetworkConfig config, PacketExecutor executor, ILogger logger, GameClientServices services)
        : base(socket, config, executor, logger)
    {
        _services = services;
        Key = RandomNumberGenerator.GetBytes(8);
    }

    /// <summary>The eight bytes the key packet carries to the client.</summary>
    internal byte[] Key { get; }

    internal GameClientServices Services => _services;

    internal GameClientState State => _state;

    /// <summary>The protocol revision the client declared, once the server accepted it.</summary>
    internal int ProtocolVersion { get; set; }

    /// <summary>Whether the client declared an allowed revision. <c>AuthLogin</c> is refused until it did.</summary>
    internal bool ProtocolOk { get; set; }

    /// <summary>The account this client logs in with, in lower case. Set once the login half is asked about it.</summary>
    internal string? Account { get; set; }

    /// <summary>The play request the login half accepted. Null until then.</summary>
    internal GameSessionKey? Session { get; private set; }

    /// <summary>Moves the client to <see cref="GameClientState.Authenticated"/> with the play request the login half accepted.</summary>
    internal void Accept(GameSessionKey session)
    {
        Session = session;
        _state = GameClientState.Authenticated;
    }

    protected override void OnDisconnected() => _services.Authentication.OnClientDisconnected(this);

    protected override ReadablePacket<GameClient>? ParsePacket(ref PacketReader reader)
    {
        var opcode = reader.ReadByte();
        if (opcode == GameClientOpcodes.Extended)
        {
            var sub = reader.ReadUInt16();
            return Route(GameClientPackets.Extended, sub, $"0xD0 0x{sub:X4}");
        }

        return Route(GameClientPackets.Standard, opcode, $"0x{opcode:X2}");
    }

    private ReadablePacket<GameClient>? Route<TKey>(IReadOnlyDictionary<TKey, GameClientPacketEntry> table, TKey key, string label)
        where TKey : notnull
    {
        if (!table.TryGetValue(key, out var entry))
        {
            _services.Ignored.Record(label, "unknown");
            return null;
        }

        if (entry.State != _state)
        {
            _services.Ignored.Record(label, $"sent in the {_state} state");
            return null;
        }

        return entry.Create();
    }
}

/// <summary>What every game client reaches: the configuration, the link, the table of accounts and the log of ignored packets.</summary>
public sealed record GameClientServices(GameClientConfig Config, ILoginLink Link, GameAuthentication Authentication, IgnoredPacketLog Ignored);
