#nullable enable
using L2.Commons.Ids;
using L2.GameServer;
using L2.GameServer.Administration;
using L2.GameServer.Clients;
using L2.GameServer.Data;
using L2.GameServer.Rl;
using L2.GameServer.World;
using L2.GameServer.Zones;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.Host.Bootstrap;

/// <summary>
/// The report of M13: one block at the end of the start-up that states what the process became. The individual sections log while they start; this
/// report gathers their totals so an operator can check a build from one place. It starts last, after the listener and the bridge, and stopping it does
/// nothing.
/// </summary>
internal sealed class StartupReport(
    ServerConfig config,
    ServerState state,
    IServiceProvider services,
    ILogger<StartupReport> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Startup report: role {Role}, configuration '{Config}', datapack '{Datapack}', database '{Database}'.",
            config.Role,
            config.SectionName,
            config.DatapackRoot,
            config.Database.Database);

        ReportDatapack();
        ReportWorld();
        ReportAdministration();
        ReportEndpoints();
        ReportObjectIds();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private void ReportDatapack()
    {
        var data = services.GetService<GameData>();
        if (data is null)
        {
            return;
        }

        logger.LogInformation(
            "Startup report: datapack {Items} items, {Skills} skill levels, {Npcs} NPC templates, {Hennas} hennas, {Pets} pets, {ArmorSets} armour sets, {Categories} categories.",
            data.Items.Count,
            data.Registries.Skills.Count,
            data.Registries.Npcs.Count,
            data.Registries.Hennas.Count,
            data.Registries.Pets.Count,
            data.Registries.ArmorSets.Count,
            data.Registries.Categories.Count);
    }

    private void ReportWorld()
    {
        var world = services.GetService<WorldRegistry>();
        var zones = services.GetService<ZoneManager>();
        if (world is null)
        {
            return;
        }

        logger.LogInformation(
            "Startup report: world holds {Objects} objects, {Players} players and {Instances} instances; {Zones} zones loaded; game time {Hour:D2}:{Minute:D2}.",
            world.Objects.Count(),
            world.Players.Count(),
            world.Instances.Count(),
            zones?.Count ?? 0,
            world.Clock.GameHour,
            world.Clock.GameMinute);
    }

    private void ReportAdministration()
    {
        var admin = services.GetService<AdminData>();
        if (admin is null)
        {
            return;
        }

        logger.LogInformation(
            "Startup report: {Levels} access levels and {Commands} administrative command rights loaded.",
            admin.Levels.Count,
            admin.Rights.Count);
    }

    private void ReportEndpoints()
    {
        var clients = services.GetService<GameClientHost>();
        if (clients?.LocalEndPoint is { } endpoint)
        {
            var revisions = config.GameClient is null ? string.Empty : string.Join(", ", config.GameClient.ProtocolRevisions);
            logger.LogInformation(
                "Startup report: game clients on {Address}:{Port}, protocol revisions {Revisions}.",
                endpoint.Address,
                endpoint.Port,
                revisions);
        }

        var bridge = services.GetService<RlBridgeConfig>();
        if (bridge is { Enabled: true })
        {
            logger.LogInformation("Startup report: training bridge on {Address}:{Port}.", bridge.BindAddress, bridge.Port);
        }
        else if (bridge is not null)
        {
            logger.LogInformation("Startup report: training bridge disabled.");
        }
    }

    private void ReportObjectIds()
    {
        IdAllocator? ids = state.ObjectIds;
        if (ids is null)
        {
            return;
        }

        logger.LogInformation("Startup report: {Free} object ids free.", ids.FreeCount);
    }
}
