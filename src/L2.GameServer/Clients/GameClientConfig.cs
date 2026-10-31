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
/// <param name="RespawnRestoreHp">The share of its maximum HP that a character gets back when it is revived in the village, from <c>RespawnRestoreHP</c>.</param>
/// <param name="RespawnRestoreMp">The share of its maximum MP that a character gets back when it is revived in the village, from <c>RespawnRestoreMP</c>.</param>
/// <param name="RespawnRestoreCp">The share of its maximum CP that a character gets back when it is revived in the village, from <c>RespawnRestoreCP</c>.</param>
public sealed record GameClientConfig(
    IPEndPoint EndPoint,
    IReadOnlyList<int> ProtocolRevisions,
    bool PacketEncryption,
    int MaxCharactersPerAccount = 7,
    int DeleteCharAfterDays = 1,
    double RespawnRestoreHp = 0.65,
    double RespawnRestoreMp = 0,
    double RespawnRestoreCp = 0)
{
    private static readonly int[] ShippedRevisions = [267, 268, 271, 273];

    /// <param name="gameServer"><c>GameServer.ini</c>.</param>
    /// <param name="player"><c>Player.ini</c>. The respawn shares are the reference's, given in per cent.</param>
    public static GameClientConfig From(IniConfigReader gameServer, IniConfigReader player) => new(
        new IPEndPoint(ParseAddress(gameServer.GetString("GameserverHostname", "0.0.0.0")), gameServer.GetInt("GameserverPort", 7777)),
        gameServer.GetIntArray("AllowedProtocolRevisions", ";", ShippedRevisions),
        gameServer.GetBool("PacketEncryption", false),
        MaxCharactersPerAccount: gameServer.GetInt("CharMaxNumber", 7),
        DeleteCharAfterDays: player.GetInt("DeleteCharAfterDays", 1),
        RespawnRestoreHp: player.GetDouble("RespawnRestoreHP", 65) / 100,
        RespawnRestoreMp: player.GetDouble("RespawnRestoreMP", 0) / 100,
        RespawnRestoreCp: player.GetDouble("RespawnRestoreCP", 0) / 100);

    /// <summary>"*" means every interface, as in the reference.</summary>
    private static IPAddress ParseAddress(string value) => value == "*" ? IPAddress.Any : IPAddress.Parse(value);
}
