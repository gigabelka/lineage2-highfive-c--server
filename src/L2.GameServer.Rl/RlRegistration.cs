#nullable enable
using L2.Commons.Ids;
using L2.Commons.Scheduling;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Sandbox;
using L2.GameServer.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace L2.GameServer.Rl;

/// <summary>Registers the bridge. It needs the world and the client side, which are registered by the game server's own registrations.</summary>
public static class RlRegistration
{
    /// <summary>
    /// Registers the bridge's services and its hosted service. The host registers it last, so it starts after the world and the clients, and stops before
    /// them, while the database is still up.
    /// </summary>
    /// <param name="config">The bridge's settings, from <c>Custom/RlBridge.ini</c>.</param>
    /// <param name="objectIds">The object id allocator. The host fills it at start-up, before the bridge can create a character.</param>
    public static IServiceCollection AddRlBridge(this IServiceCollection services, RlBridgeConfig config, Func<IdAllocator?> objectIds)
    {
        services.AddSingleton(config);
        services.AddSingleton(provider => new SandboxSpawner(
            provider.GetRequiredService<WorldRegistry>(),
            provider.GetRequiredService<GameData>().Registries.Npcs,
            () => (objectIds() ?? throw new InvalidOperationException("The object id allocator is not ready.")).GetNextId()));
        services.AddSingleton(provider => provider.GetRequiredService<WorldRegistry>().Notices);
        services.AddSingleton<AgentRegistry>();
        services.AddSingleton<EpisodeManager>();
        services.AddSingleton<AgentFactory>();
        services.AddSingleton<ObservationBuilder>();
        services.AddSingleton<ActionExecutor>();
        services.AddSingleton<EventCollector>();
        services.AddSingleton(provider => new RlBridge(
            provider.GetRequiredService<AgentRegistry>(),
            provider.GetRequiredService<EpisodeManager>(),
            provider.GetRequiredService<AgentFactory>(),
            provider.GetRequiredService<EventCollector>(),
            provider.GetRequiredService<ObservationBuilder>(),
            provider.GetRequiredService<ActionExecutor>(),
            provider.GetRequiredService<WorldRegistry>(),
            provider.GetRequiredService<IScheduler>(),
            objectIds,
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<L2EnvService>();
        services.AddSingleton<RlBridgeServer>();
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<RlBridgeServer>());
        return services;
    }
}
