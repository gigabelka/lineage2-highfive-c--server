#nullable enable
using L2.GameServer.World;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Bootstrap;

/// <summary>
/// The World section of the game half's start-up, after the database and the object ids and before the link to the login half.
/// The region grid fills on first use, so this section reports what the world is and checks that it can be built.
/// </summary>
internal sealed class GameWorldBootstrap(WorldRegistry registry, WorldConfig config, ILogger<GameWorldBootstrap> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "World: region grid {X} x {Y} x {Z}, 2048 x 2048 x 2000 units per region; grids always on: {AlwaysOn}; neighbours turn on after {TurnOn} and off after {TurnOff}.",
            WorldGeometry.RegionsX,
            WorldGeometry.RegionsY,
            WorldGeometry.RegionsZ,
            config.GridsAlwaysOn,
            config.NeighborTurnOnTime,
            config.NeighborTurnOffTime);
        logger.LogInformation(
            "World: reserved instances {Multiverse} (any) and {Universe} (shared) are registered; {Players} players online.",
            WorldRegistry.MultiverseInstanceId,
            WorldRegistry.UniverseInstanceId,
            registry.Players.Count());
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
