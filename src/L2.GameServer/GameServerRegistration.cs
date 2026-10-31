#nullable enable
using L2.GameServer.Link;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace L2.GameServer;

/// <summary>Registers the game half's services. Only the link exists in M2; the rest of the game server is added by later milestones.</summary>
public static class GameServerRegistration
{
    public static IServiceCollection AddGameServerLink(this IServiceCollection services, GameLinkConfig config)
    {
        services.AddSingleton(config);
        services.AddSingleton<GameLinkHost>();
        services.AddSingleton<ILoginLink>(provider => provider.GetRequiredService<GameLinkHost>());
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<GameLinkHost>());
        return services;
    }
}
