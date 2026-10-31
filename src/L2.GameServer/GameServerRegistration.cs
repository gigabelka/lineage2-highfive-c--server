#nullable enable
using L2.GameServer.Bootstrap;
using L2.GameServer.Instances;
using L2.GameServer.Link;
using L2.GameServer.Movement;
using L2.GameServer.Time;
using L2.GameServer.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace L2.GameServer;

/// <summary>Registers the game half's services. The world comes first in M3; the rest of the game server is added by later milestones.</summary>
public static class GameServerRegistration
{
    /// <summary>
    /// Registers the world: the region grid and the registry. The world section of the bootstrap is a hosted service, and the host
    /// registers it before the link so that the world is ready when the login half is told about this server.
    /// </summary>
    public static IServiceCollection AddGameWorld(this IServiceCollection services, WorldConfig config)
    {
        services.AddSingleton(config);
        services.AddSingleton<WorldRegionGrid>();
        services.AddSingleton<GameTimeTaskManager>();
        services.AddSingleton<MovementTaskManager>();
        services.AddSingleton<WorldRegistry>();
        services.AddSingleton<IInstanceManager, InstanceManager>();
        services.AddHostedService<GameWorldBootstrap>();
        return services;
    }

    public static IServiceCollection AddGameServerLink(this IServiceCollection services, GameLinkConfig config)
    {
        services.AddSingleton(config);
        services.AddSingleton<GameLinkHost>();
        services.AddSingleton<ILoginLink>(provider => provider.GetRequiredService<GameLinkHost>());
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<GameLinkHost>());
        return services;
    }
}
