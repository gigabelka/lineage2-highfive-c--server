// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/config/LoginConfig.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net;
using L2.Commons.Config;

namespace L2.LoginServer.Config;

/// <summary>
/// Typed view of <c>LoginServer.ini</c>, and of the link port that <c>Shared.ini</c> holds. The keys and their meaning follow
/// the reference; the values the shipped file sets are the ones the server runs with.
/// </summary>
/// <param name="ClientEndPoint">Where the client connections are accepted.</param>
/// <param name="LinkEndPoint">Where the game servers connect.</param>
/// <param name="AcceptNewGameServer">Whether a game server with an unknown id may register.</param>
/// <param name="ShowLicence">Whether the client gets a <c>LoginOk</c> before the server list, and so presents its login pair.</param>
/// <param name="AutoCreateAccounts">Whether an unknown login creates an account.</param>
/// <param name="TryBeforeBan">Failed logins from one address before it is banned.</param>
/// <param name="BlockAfterBan">How long an address that failed too often stays banned.</param>
public sealed record LoginServerConfig(
    IPEndPoint ClientEndPoint,
    IPEndPoint LinkEndPoint,
    bool AcceptNewGameServer,
    bool ShowLicence,
    bool AutoCreateAccounts,
    int TryBeforeBan,
    TimeSpan BlockAfterBan,
    FloodSettings Flood)
{
    /// <param name="ini"><c>LoginServer.ini</c>.</param>
    /// <param name="linkPort">The link port from <c>Shared.ini</c>.</param>
    public static LoginServerConfig From(IniConfigReader ini, int linkPort) => new(
        ClientEndPoint: new IPEndPoint(ParseAddress(ini.GetString("LoginserverHostname", "0.0.0.0")), ini.GetInt("LoginserverPort", 2106)),
        LinkEndPoint: new IPEndPoint(ParseAddress(ini.GetString("LoginHostname", "127.0.0.1")), linkPort),
        AcceptNewGameServer: ini.GetBool("AcceptNewGameServer", true),
        ShowLicence: ini.GetBool("ShowLicence", true),
        AutoCreateAccounts: ini.GetBool("AutoCreateAccounts", true),
        TryBeforeBan: Math.Max(1, ini.GetInt("LoginTryBeforeBan", 5)),
        BlockAfterBan: TimeSpan.FromSeconds(ini.GetInt("LoginBlockAfterBan", 900)),
        Flood: FloodSettings.From(ini));

    /// <summary>"*" means every interface, as in the reference.</summary>
    private static IPAddress ParseAddress(string value) => value == "*" ? IPAddress.Any : IPAddress.Parse(value);
}

/// <summary>The connection limits of the link listener. They apply only when <see cref="Enabled"/> is set.</summary>
/// <param name="FastConnectionLimit">Connections from one address that count as a burst.</param>
/// <param name="NormalConnectionTime">The gap that ends a burst.</param>
/// <param name="FastConnectionTime">The shortest gap allowed between two connections from one address.</param>
/// <param name="MaxConnectionPerIp">The most connections one address may hold open.</param>
public sealed record FloodSettings(
    bool Enabled,
    int FastConnectionLimit,
    TimeSpan NormalConnectionTime,
    TimeSpan FastConnectionTime,
    int MaxConnectionPerIp)
{
    public static FloodSettings From(IniConfigReader ini) => new(
        Enabled: ini.GetBool("EnableFloodProtection", false),
        FastConnectionLimit: ini.GetInt("FastConnectionLimit", 15),
        NormalConnectionTime: TimeSpan.FromMilliseconds(ini.GetInt("NormalConnectionTime", 700)),
        FastConnectionTime: TimeSpan.FromMilliseconds(ini.GetInt("FastConnectionTime", 350)),
        MaxConnectionPerIp: ini.GetInt("MaxConnectionPerIP", 50));
}
