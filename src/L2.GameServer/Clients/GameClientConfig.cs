#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/ServerConfig.java (the client port, the protocol list and the encryption flag) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net;
using L2.Commons.Config;

namespace L2.GameServer.Clients;

/// <summary>The client side of <c>GameServer.ini</c>: where the clients connect, which protocol revisions they may speak, and the encryption flag.</summary>
/// <param name="EndPoint">Where the client connections are accepted, from <c>GameserverHostname</c> and <c>GameserverPort</c>.</param>
/// <param name="ProtocolRevisions">The revisions the server accepts, from <c>AllowedProtocolRevisions</c>.</param>
/// <param name="PacketEncryption">The value of <c>PacketEncryption</c>. The host refuses <c>true</c>, because the game cipher is not wired in yet.</param>
/// <param name="MaxCharactersPerAccount">The value of <c>CharMaxNumber</c>, from <c>GameServer.ini</c>.</param>
/// <param name="DeleteCharAfterDays">The value of <c>DeleteCharAfterDays</c>, from <c>Player.ini</c>. 0 removes a deleted character at once.</param>
public sealed record GameClientConfig(
    IPEndPoint EndPoint,
    IReadOnlyList<int> ProtocolRevisions,
    bool PacketEncryption,
    int MaxCharactersPerAccount = 7,
    int DeleteCharAfterDays = 1)
{
    private static readonly int[] ShippedRevisions = [267, 268, 271, 273];

    /// <param name="gameServer"><c>GameServer.ini</c>.</param>
    /// <param name="player"><c>Player.ini</c>.</param>
    public static GameClientConfig From(IniConfigReader gameServer, IniConfigReader player) => new(
        new IPEndPoint(ParseAddress(gameServer.GetString("GameserverHostname", "0.0.0.0")), gameServer.GetInt("GameserverPort", 7777)),
        gameServer.GetIntArray("AllowedProtocolRevisions", ";", ShippedRevisions),
        gameServer.GetBool("PacketEncryption", false),
        MaxCharactersPerAccount: gameServer.GetInt("CharMaxNumber", 7),
        DeleteCharAfterDays: player.GetInt("DeleteCharAfterDays", 1));

    /// <summary>"*" means every interface, as in the reference.</summary>
    private static IPAddress ParseAddress(string value) => value == "*" ? IPAddress.Any : IPAddress.Parse(value);
}
