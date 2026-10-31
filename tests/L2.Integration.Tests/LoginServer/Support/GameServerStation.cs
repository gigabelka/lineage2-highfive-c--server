using System.Net;
using L2.GameServer.Link;
using Microsoft.Extensions.Logging.Abstractions;

namespace L2.Integration.Tests.LoginServer.Support;

/// <summary>
/// A game server's link, started the way the game half starts it: the <see cref="GameLinkHost"/> connects to the login half and keeps
/// the link up. The hex id file is in a temporary folder, so each station can be restarted with the identity of the one before.
/// </summary>
internal sealed class GameServerStation : IAsyncDisposable
{
    private readonly GameLinkHost _host;

    private GameServerStation(GameLinkHost host, string folder)
    {
        _host = host;
        Folder = folder;
    }

    /// <summary>The folder with <c>hexid.txt</c>.</summary>
    public string Folder { get; }

    public GameLinkHost Link => _host;

    public static GameServerStation Start(int linkPort, string folder)
    {
        Directory.CreateDirectory(folder);
        var config = new GameLinkConfig(
            LoginHost: IPAddress.Loopback.ToString(),
            LinkPort: linkPort,
            RequestServerId: 1,
            AcceptAlternateId: true,
            ServerPort: 7777,
            MaxPlayers: 100,
            ServerListType: 0x40,
            ServerListAge: 0,
            Brackets: false,
            GmOnly: false,
            RetryMin: TimeSpan.FromMilliseconds(100),
            RetryMax: TimeSpan.FromMilliseconds(500),
            Addresses: [("0.0.0.0/0", "127.0.0.1")],
            HexIdPath: Path.Combine(folder, "hexid.txt"));
        var host = new GameLinkHost(config, NullLoggerFactory.Instance, NullLogger<GameLinkHost>.Instance);
        _ = host.StartAsync(CancellationToken.None);
        return new GameServerStation(host, folder);
    }

    /// <summary>Stops the link and closes its connection, as a restarting game server does.</summary>
    public async Task StopAsync()
    {
        await _host.StopAsync(CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _host.Dispose();
    }
}
