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
public sealed record GameClientConfig(IPEndPoint EndPoint, IReadOnlyList<int> ProtocolRevisions, bool PacketEncryption)
{
    private static readonly int[] ShippedRevisions = [267, 268, 271, 273];

    public static GameClientConfig From(IniConfigReader gameServer) => new(
        new IPEndPoint(ParseAddress(gameServer.GetString("GameserverHostname", "0.0.0.0")), gameServer.GetInt("GameserverPort", 7777)),
        gameServer.GetIntArray("AllowedProtocolRevisions", ";", ShippedRevisions),
        gameServer.GetBool("PacketEncryption", false));

    /// <summary>"*" means every interface, as in the reference.</summary>
    private static IPAddress ParseAddress(string value) => value == "*" ? IPAddress.Any : IPAddress.Parse(value);
}
