using L2.Commons.Crypto;
using L2.Commons.Database;
using L2.LoginServer.Accounts;
using L2.LoginServer.GameServers;
using L2.LoginServer.Link;
using L2.LoginServer.Login;
using L2.LoginServer.Security;
using L2.Network.Crypto;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace L2.LoginServer;

/// <summary>Registers the login half's services in the host. The host passes the paths and the configuration it has read.</summary>
public static class LoginServerRegistration
{
    public static IServiceCollection AddLoginServer(this IServiceCollection services, LoginServerSettings settings)
    {
        services.AddSingleton(settings);
        services.AddSingleton(settings.Login);
        services.AddSingleton<RsaKeyPool>(_ => new RsaKeyPool());
        services.AddSingleton<SessionKeyPool>();
        services.AddSingleton<IAccountStore>(provider => new MySqlAccountStore(
            provider.GetRequiredService<IDbConnectionFactory>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IGameServerStore>(provider => new MySqlGameServerStore(provider.GetRequiredService<IDbConnectionFactory>()));
        services.AddSingleton(_ => ServerNameTable.Load(settings.ServerNamesPath));
        services.AddSingleton<GameServerRegistry>();
        services.AddSingleton(provider => BannedIpList.Load(settings.BannedIpPath, provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<FailedLoginTracker>();
        services.AddSingleton(provider => new ConnectionThrottle(settings.Login.Flood, provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<LoginController>();
        services.AddHostedService<LoginServerHost>();
        return services;
    }
}
