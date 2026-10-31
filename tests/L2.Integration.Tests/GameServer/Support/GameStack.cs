using System.Net;
using System.Threading;
using L2.GameServer.Characters;
using L2.GameServer.Clients;
using L2.GameServer.Data;
using L2.Network.Config;
using L2.Network.Transport;
using Microsoft.Extensions.Logging.Abstractions;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// The client side of the game half assembled without the host: the client listener, the table of accounts and the ignored-packet log, over
/// <see cref="FakeLoginLink"/>. The listener binds to a free loopback port, so tests can run side by side.
/// </summary>
internal sealed class GameStack : IAsyncDisposable
{
    private readonly PacketExecutor _executor;
    private readonly ConnectionListener<GameClient> _listener;

    private GameStack(PacketExecutor executor, ConnectionListener<GameClient> listener, FakeLoginLink link)
    {
        _executor = executor;
        _listener = listener;
        Link = link;
    }

    public FakeLoginLink Link { get; }

    public IPEndPoint ClientEndPoint => _listener.LocalEndPoint;

    /// <summary>Starts the client side with the revisions the shipped file allows and the given id from the link.</summary>
    public static GameStack Start(int serverId = 2, ICharacterStore? characters = null, int deleteAfterDays = 1)
    {
        var link = new FakeLoginLink(serverId);
        var config = new GameClientConfig(
            new IPEndPoint(IPAddress.Loopback, 0),
            [267, 268, 271, 273],
            PacketEncryption: false,
            MaxCharactersPerAccount: 7,
            DeleteCharAfterDays: deleteAfterDays);
        var network = new NetworkConfig(
            ShutdownWaitTime: TimeSpan.FromSeconds(2),
            ThreadPriority: ThreadPriority.Normal,
            DropPackets: false,
            DropPacketThreshold: 2500,
            ThreadPoolSize: 2,
            PacketBacklog: 256,
            ListenBacklog: 100);

        var executor = new PacketExecutor(2, ThreadPriority.Normal, NullLogger.Instance);
        var services = new GameClientServices(
            config,
            link,
            new GameAuthentication(link),
            new IgnoredPacketLog(NullLogger<IgnoredPacketLog>.Instance),
            new CharacterList(characters ?? new FakeCharacterStore(), TimeProvider.System, deleteAfterDays),
            GameData.Load(DatapackFixture.Root),
            TimeProvider.System,
            () => 600);
        var listener = new ConnectionListener<GameClient>(
            config.EndPoint,
            socket => new GameClient(socket, network, executor, NullLogger.Instance, services),
            network,
            executor,
            NullLogger.Instance);
        listener.Start();

        return new GameStack(executor, listener, link);
    }

    public async ValueTask DisposeAsync()
    {
        await _listener.StopAsync();
        _executor.Dispose();
    }
}
