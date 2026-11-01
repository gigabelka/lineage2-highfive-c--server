#nullable enable
using L2.GameServer.Handlers;
using L2.GameServer.Skills.Targets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Administration;

/// <summary>
/// Registers the administration of M12a: the access data, the pages, the eleven handler registries, the dispatchers and the commands the sandbox needs.
/// </summary>
public static class AdministrationRegistration
{
    /// <summary>
    /// Registers the administration. The host calls it after the world, whose registry, templates and spawner the commands read, and before the client
    /// side, which dispatches the commands of a client.
    /// </summary>
    /// <param name="configDirectory">The merged configuration directory, which holds <c>AccessLevels.xml</c> and <c>AdminCommands.xml</c>.</param>
    /// <param name="datapackRoot">The datapack root, which holds <c>data/html/admin</c>.</param>
    /// <param name="logDirectory">The log directory, under which the GM audit writes <c>GMAudit/</c>.</param>
    public static IServiceCollection AddAdministration(this IServiceCollection services, string configDirectory, string datapackRoot, string logDirectory)
    {
        services.AddSingleton(provider => AdminData.Load(
            configDirectory,
            provider.GetRequiredService<ILogger<AdminData>>()));
        services.AddSingleton(_ => new GMAudit(logDirectory));
        services.AddSingleton(_ => ClassMasterData.Load(configDirectory));
        services.AddSingleton(provider => new AdminHtml(Path.Combine(datapackRoot, "data", "html", "admin")));
        services.AddSingleton(provider => new GameShutdown(
            provider.GetRequiredService<IHostApplicationLifetime>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<GameShutdown>>()));

        services.AddSingleton<IAdminCommandHandler, AdminAdmin>();
        services.AddSingleton<IAdminCommandHandler, AdminHelp>();
        services.AddSingleton<IAdminCommandHandler, AdminHtmlCommand>();
        // The spawn and item commands are also reachable as concrete services, because the summon command delegates to them.
        services.AddSingleton<AdminSpawn>();
        services.AddSingleton<IAdminCommandHandler>(provider => provider.GetRequiredService<AdminSpawn>());
        services.AddSingleton<IAdminCommandHandler, AdminTeleport>();
        services.AddSingleton<IAdminCommandHandler, AdminGoto>();
        services.AddSingleton<IAdminCommandHandler, AdminRecall>();
        services.AddSingleton<IAdminCommandHandler, AdminKill>();
        services.AddSingleton<IAdminCommandHandler, AdminHeal>();
        services.AddSingleton<IAdminCommandHandler, AdminRes>();
        services.AddSingleton<IAdminCommandHandler, AdminInvul>();
        services.AddSingleton<IAdminCommandHandler, AdminLevel>();
        services.AddSingleton<AdminCreateItem>();
        services.AddSingleton<IAdminCommandHandler>(provider => provider.GetRequiredService<AdminCreateItem>());
        services.AddSingleton<IAdminCommandHandler, AdminEnchant>();
        services.AddSingleton<IAdminCommandHandler, AdminHenna>();
        services.AddSingleton<IAdminCommandHandler, AdminWarehouse>();
        services.AddSingleton<IAdminCommandHandler, AdminReleaseElement>();
        services.AddSingleton<IAdminCommandHandler, AdminTarget>();
        services.AddSingleton<IAdminCommandHandler, AdminGm>();
        services.AddSingleton<IAdminCommandHandler, AdminShutdown>();
        services.AddSingleton<IAdminCommandHandler, AdminReload>();
        services.AddSingleton<IAdminCommandHandler, AdminMenu>();
        services.AddSingleton<IAdminCommandHandler, AdminEditChar>();
        services.AddSingleton<IAdminCommandHandler, AdminExpSp>();
        services.AddSingleton<IAdminCommandHandler, AdminBuffs>();
        services.AddSingleton<IAdminCommandHandler, AdminSkill>();
        services.AddSingleton<IAdminCommandHandler, AdminDestroyItems>();
        services.AddSingleton<IAdminCommandHandler, AdminSummon>();
        services.AddSingleton<IAdminCommandHandler, AdminDelete>();

        services.AddSingleton<IAdminCommandHandler, AdminKick>();
        services.AddSingleton<IAdminCommandHandler, AdminGmChat>();
        services.AddSingleton<IAdminCommandHandler, AdminGmSpeed>();
        services.AddSingleton<IAdminCommandHandler, AdminOnline>();
        services.AddSingleton<IAdminCommandHandler, AdminServerInfo>();
        services.AddSingleton<IAdminCommandHandler, AdminChangeAccessLevel>();
        services.AddSingleton<IAdminCommandHandler, AdminZone>();
        services.AddSingleton<IAdminCommandHandler, AdminInstance>();
        services.AddSingleton<IAdminCommandHandler, AdminAnnounce>();
        services.AddSingleton<IAdminCommandHandler, AdminBan>();
        services.AddSingleton<IVoicedCommandHandler, ClassMasterCommands>();

        services.AddSingleton(provider =>
        {
            var registries = HandlerRegistries.CreateEmpty();
            registries.Admin.RegisterAll(provider.GetServices<IAdminCommandHandler>());
            registries.Voiced.RegisterAll(provider.GetServices<IVoicedCommandHandler>());
            registries.Item.RegisterAll(provider.GetServices<IItemHandler>());
            registries.Target.RegisterAll(TargetHandlers.Table.Values);
            return registries;
        });
        services.AddSingleton<AdminCommandHandler>();
        services.AddSingleton<VoicedCommandHandler>();
        return services;
    }
}
