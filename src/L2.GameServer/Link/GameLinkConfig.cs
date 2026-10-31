#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/ServerConfig.java (the link and the address table) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Xml.Linq;
using L2.Commons.Config;

namespace L2.GameServer.Link;

/// <summary>
/// The values the game half reads for its link to the login half: where the login half is, how the server identifies itself, and the
/// address table it registers with. The keys and defaults follow the reference; the shipped files set the values the server runs with.
/// </summary>
/// <param name="LoginHost">The address of the login half.</param>
/// <param name="LinkPort">The link port from <c>Shared.ini</c>.</param>
/// <param name="RequestServerId">The id the server asks for when <c>hexid.txt</c> does not name one.</param>
/// <param name="AcceptAlternateId">Whether the server accepts another id when its hex id does not match the one registered.</param>
/// <param name="ServerPort">The port clients connect to; it is sent in the registration.</param>
/// <param name="MaxPlayers">The number of players the server accepts.</param>
/// <param name="ServerListType">The type bits of the server list entry.</param>
/// <param name="ServerListAge">The age limit shown in the server list.</param>
/// <param name="Brackets">Whether the server list shows brackets around the server name.</param>
/// <param name="GmOnly">Whether the server starts in GM-only mode.</param>
/// <param name="RetryMin">The first wait before the link is retried. It doubles after each failed attempt.</param>
/// <param name="RetryMax">The longest wait between two attempts.</param>
/// <param name="Addresses">The address table: subnet and address, in order. The last entry is <c>0.0.0.0/0</c>.</param>
/// <param name="HexIdPath">The file that keeps the server's hex id and id.</param>
public sealed record GameLinkConfig(
    string LoginHost,
    int LinkPort,
    int RequestServerId,
    bool AcceptAlternateId,
    int ServerPort,
    int MaxPlayers,
    int ServerListType,
    int ServerListAge,
    bool Brackets,
    bool GmOnly,
    TimeSpan RetryMin,
    TimeSpan RetryMax,
    IReadOnlyList<(string Subnet, string Address)> Addresses,
    string HexIdPath)
{
    /// <summary>The bit of each server-list type name, as <c>ServerListType</c> spells them.</summary>
    private static readonly Dictionary<string, int> TypeBits = new(StringComparer.OrdinalIgnoreCase)
    {
        ["normal"] = 0x01,
        ["relax"] = 0x02,
        ["test"] = 0x04,
        ["nolabel"] = 0x08,
        ["restricted"] = 0x10,
        ["event"] = 0x20,
        ["free"] = 0x40,
    };

    /// <param name="gameServer"><c>GameServer.ini</c>.</param>
    /// <param name="general"><c>General.ini</c>, which holds <c>ServerGMOnly</c>.</param>
    /// <param name="linkPort">The link port from <c>Shared.ini</c>.</param>
    /// <param name="configDirectory">The configuration folder, which holds the address files and <c>hexid.txt</c>.</param>
    public static GameLinkConfig From(IniConfigReader gameServer, IniConfigReader general, int linkPort, string configDirectory) => new(
        LoginHost: gameServer.GetString("LoginHost", "127.0.0.1"),
        LinkPort: linkPort,
        RequestServerId: gameServer.GetInt("RequestServerID", 1),
        AcceptAlternateId: gameServer.GetBool("AcceptAlternateID", true),
        ServerPort: gameServer.GetInt("GameserverPort", 7777),
        MaxPlayers: gameServer.GetInt("MaximumOnlineUsers", 100),
        ServerListType: ParseTypeBits(gameServer.GetString("ServerListType", "Free")),
        ServerListAge: gameServer.GetInt("ServerListAge", 0),
        Brackets: gameServer.GetBool("ServerListBrackets", false),
        GmOnly: general.GetBool("ServerGMOnly", false),
        RetryMin: TimeSpan.FromSeconds(Math.Max(1, gameServer.GetInt("LinkRetryMin", 1))),
        RetryMax: TimeSpan.FromSeconds(Math.Max(1, gameServer.GetInt("LinkRetryMax", 30))),
        Addresses: LoadAddresses(configDirectory),
        HexIdPath: Path.Combine(configDirectory, "hexid.txt"));

    /// <summary>
    /// Reads the address table from <c>ipconfig.xml</c>, or from <c>default-ipconfig.xml</c> when that file is absent. The root
    /// <c>address</c> attribute is the address for <c>0.0.0.0/0</c>, which every client matches last.
    /// </summary>
    public static IReadOnlyList<(string Subnet, string Address)> LoadAddresses(string configDirectory)
    {
        var path = File.Exists(Path.Combine(configDirectory, "ipconfig.xml"))
            ? Path.Combine(configDirectory, "ipconfig.xml")
            : Path.Combine(configDirectory, "default-ipconfig.xml");
        var pairs = new List<(string Subnet, string Address)>();
        var rootAddress = "127.0.0.1";
        if (File.Exists(path))
        {
            var root = XDocument.Load(path).Root;
            rootAddress = (string?)root?.Attribute("address") ?? rootAddress;
            foreach (var define in root?.Elements("define") ?? [])
            {
                pairs.Add(((string?)define.Attribute("subnet") ?? "0.0.0.0/0", (string?)define.Attribute("address") ?? rootAddress));
            }
        }

        pairs.Add(("0.0.0.0/0", rootAddress));
        return pairs;
    }

    /// <summary>The type bits of a comma-separated list of names. Unknown names are ignored, as in the reference.</summary>
    private static int ParseTypeBits(string value)
    {
        var bits = 0;
        foreach (var name in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (TypeBits.TryGetValue(name, out var bit))
            {
                bits |= bit;
            }
        }

        return bits;
    }
}
