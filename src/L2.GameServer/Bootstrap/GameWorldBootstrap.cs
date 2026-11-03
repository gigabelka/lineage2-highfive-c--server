#nullable enable
using L2.GameServer.Combat;
using L2.GameServer.Effects;
using L2.GameServer.Movement;
using L2.GameServer.Skills;
using L2.GameServer.AI;
using L2.GameServer.Actors;
using L2.GameServer.Items;
using L2.GameServer.Summons;
using L2.GameServer.Time;
using L2.GameServer.World;
using L2.GameServer.Zones;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Bootstrap;

/// <summary>
/// The World section of the game half's start-up, after the database and the object ids and before the link to the login half. The
/// clock starts first, because the loaders, the movement, the effects and the casts read its tick. The region grid fills on first use, so this section reports
/// what the world is and starts its periodic tasks.
/// </summary>
internal sealed class GameWorldBootstrap(
    WorldRegistry registry,
    WorldConfig config,
    GameTimeTaskManager clock,
    MovementTaskManager movement,
    EffectTaskManager effects,
    SkillCastTaskManager casts,
    HitTaskManager hits,
    PlayerAiTaskManager playerAi,
    ZoneTaskManager zoneTasks,
    AttackableTaskManager attackableTasks,
    GroundItemTaskManager groundItems,
    SummonTaskManager summonTasks,
    RegenerationTaskManager regeneration,
    ILogger<GameWorldBootstrap> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        clock.Start();
        movement.Start();
        effects.Start();
        casts.Start();
        hits.Start();
        playerAi.Start();
        zoneTasks.Start();
        attackableTasks.Start();
        groundItems.Start();
        summonTasks.Start();
        regeneration.Start();
        logger.LogInformation("World: {Zones} zones loaded.", registry.Zones.Count);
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
        logger.LogInformation(
            "Game time: in-game {Hour:D2}:{Minute:D2}, {Night}; a tick every {Millis} ms.",
            clock.GameHour,
            clock.GameMinute,
            clock.IsNight ? "night" : "day",
            GameTimeTaskManager.MillisInTick);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        regeneration.Stop();
        groundItems.Stop();
        attackableTasks.Stop();
        zoneTasks.Stop();
        playerAi.Stop();
        hits.Stop();
        casts.Stop();
        effects.Stop();
        movement.Stop();
        clock.Stop();
        return Task.CompletedTask;
    }
}
