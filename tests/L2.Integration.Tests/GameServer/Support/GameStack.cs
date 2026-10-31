using System.Net;
using System.Threading;
using L2.Commons.Config;
using L2.Commons.Ids;
using L2.GameServer.Characters;
using L2.GameServer.Clients;
using L2.GameServer.Data;
using L2.GameServer.Sandbox;
using L2.GameServer.World;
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

    /// <summary>
    /// Starts the client side with the revisions the shipped file allows and the given id from the link. The creation rules are the shipped
    /// <c>Custom/</c> values, and the new characters get object ids from 100000 on.
    /// </summary>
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

        var store = characters ?? new FakeCharacterStore();
        var data = GameData.Load(DatapackFixture.Root);
        var ids = new IdAllocator(new IdManagerConfig(false, 100_000, 200_000, 1_000, 0.8, 1.5), []);
        var creation = new CharacterCreation(
            store,
            config.MaxCharactersPerAccount,
            new CharacterCreationConfig(
                NameTemplate: ".*",
                ForbiddenNames: ["annou", "ammou", "amnou", "anmou", "anou", "amou"],
                AllowedRaces: new HashSet<Race> { Race.Human, Race.Elf, Race.DarkElf, Race.Orc, Race.Dwarf },
                StartingVitalityPoints: 20_000,
                StartingTitle: string.Empty),
            data,
            new SandboxConfig(new Location(82512, 148649, -3495)),
            TimeProvider.System,
            () => ids,
            NullLogger<CharacterCreation>.Instance);

        var executor = new PacketExecutor(2, ThreadPriority.Normal, NullLogger.Instance);
        var services = new GameClientServices(
            config,
            link,
            new GameAuthentication(link),
            new IgnoredPacketLog(NullLogger<IgnoredPacketLog>.Instance),
            new CharacterList(store, TimeProvider.System, deleteAfterDays),
            creation,
            data,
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
