#nullable enable
using L2.Commons.Ids;
using L2.GameServer.AI;
using L2.GameServer.Actors;
using L2.GameServer.Bootstrap;
using L2.GameServer.Characters;
using L2.GameServer.Clients;
using L2.GameServer.Combat;
using L2.GameServer.Data;
using L2.GameServer.Effects;
using L2.GameServer.Groups;
using L2.GameServer.Handlers;
using L2.GameServer.Instances;
using L2.GameServer.Items;
using L2.GameServer.Items.Handlers;
using L2.GameServer.Link;
using L2.GameServer.Movement;
using L2.GameServer.Sandbox;
using L2.GameServer.Security;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Summons;
using L2.GameServer.Time;
using L2.GameServer.World;
using L2.GameServer.Zones;
using L2.Network.Config;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.GameServer;

/// <summary>Registers the game half's services. The world comes first in M3; the rest of the game server is added by later milestones.</summary>
public static class GameServerRegistration
{
    /// <summary>
    /// Registers the world: the region grid and the registry. The world section of the bootstrap is a hosted service, and the host
    /// registers it before the link so that the world is ready when the login half is told about this server.
    /// </summary>
    /// <param name="datapackRoot">The datapack root, which holds <c>data/</c>. The tables of the world are read from it once.</param>
    /// <param name="datapack">The custom-file switches of <c>General.ini</c>.</param>
    /// <param name="items">The item settings: the multiplier of the items an extractable item or a restoration gives.</param>
    /// <param name="combat">The combat settings: the formula settings and the class multipliers.</param>
    /// <param name="skills">The skill and effect settings: the buff limits, the effect tick, and the duration and reuse overrides.</param>
    /// <param name="parties">The party settings: the range of a shared kill, the leader rule, the experience cutoff and the party rates.</param>
    /// <param name="zones">The zone settings: the peace mode.</param>
    /// <param name="sandbox">The sandbox point, which a boss's lair sends a character to when it refuses it.</param>
    /// <param name="ai">The monster settings: the drift from the spawn, the corpse's time, and the aggro rules of the peace zones.</param>
    /// <param name="objectIds">The object id allocator, which the world takes the ids of the servitors it summons from. The host fills it at start-up.</param>
    public static IServiceCollection AddGameWorld(
        this IServiceCollection services,
        WorldConfig config,
        string datapackRoot,
        DatapackOptions datapack,
        ItemSettings items,
        CombatSettings combat,
        SkillSettings skills,
        PartySettings parties,
        ZoneSettings zones,
        SandboxConfig sandbox,
        AiSettings ai,
        Func<IdAllocator?> objectIds)
    {
        services.AddSingleton(config);
        services.AddSingleton(sandbox);
        services.AddSingleton(_ => GameData.Load(datapackRoot, datapack));
        services.AddSingleton(provider => provider.GetRequiredService<GameData>().Registries.Categories);
        services.AddSingleton(provider => provider.GetRequiredService<GameData>().Items);
        services.AddSingleton(items);
        services.AddSingleton(provider => CombatTables.From(provider.GetRequiredService<GameData>(), combat.Rules, combat.ClassBalance));
        services.AddSingleton(skills);
        services.AddSingleton(parties);
        services.AddSingleton(provider => new SkillTable(
            (id, level) => provider.GetRequiredService<GameData>().Registries.Skills.Find(id, level),
            skills,
            new DatapackEffectFactory(),
            id => provider.GetRequiredService<GameData>().Registries.Skills.IsEnchantable(id)));
        services.AddSingleton(provider => ZoneManager.Load(
            Path.Combine(datapackRoot, "data", "zones"),
            zones,
            sandbox.StartPoint,
            provider.GetRequiredService<ILogger<ZoneManager>>()));
        services.AddSingleton<WorldRegionGrid>();
        services.AddSingleton<GameTimeTaskManager>();
        services.AddSingleton<MovementTaskManager>();
        services.AddSingleton<EffectTaskManager>();
        services.AddSingleton<SkillCastTaskManager>();
        services.AddSingleton<ZoneTaskManager>();
        services.AddSingleton(ai);
        services.AddSingleton<AttackableTaskManager>();
        services.AddSingleton<GroundItemTaskManager>();
        services.AddSingleton<HitTaskManager>();
        services.AddSingleton<PlayerAiTaskManager>();
        services.AddSingleton<SummonTaskManager>();
        services.AddSingleton<RegenerationTaskManager>();
        services.AddSingleton(provider => provider.GetRequiredService<GameData>().Registries.Npcs);
        services.AddSingleton(new ObjectIdSource(() => (objectIds() ?? throw new InvalidOperationException("The object id allocator is not ready.")).GetNextId()));
        services.AddSingleton(provider => new SandboxSpawner(
            provider.GetRequiredService<WorldRegistry>(),
            provider.GetRequiredService<GameData>().Registries.Npcs,
            provider.GetRequiredService<ObjectIdSource>().Next));
        services.AddSingleton<WorldRegistry>();
        services.AddSingleton<IInstanceManager, InstanceManager>();

        // The item handlers. The table they are put in is built by the administration registration, which creates every handler registry.
        services.AddSingleton<IItemHandler, EnchantScrolls>();
        services.AddSingleton<IItemHandler, Shots>();
        services.AddSingleton<IItemHandler, ItemSkills>();
        services.AddSingleton<IItemHandler, ExtractableItems>();
        services.AddSingleton<IItemHandler, EnchantAttributeHandler>();
        services.AddSingleton<IItemHandler, Calculator>();
        services.AddSingleton<IItemHandler, RollingDice>();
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

    /// <summary>
    /// Registers the client side: the table of accounts, the characters and their creation, the log of ignored packets and the listener. The host registers
    /// it after the link, so the link exists when the first client asks for a play check. The datapack tables are the world's, registered by
    /// <see cref="AddGameWorld"/>.
    /// </summary>
    /// <param name="objectIds">The object id allocator. The host fills it at start-up, before any client can create a character.</param>
    /// <param name="flood">The flood protectors of <c>FloodProtector.ini</c>.</param>
    /// <param name="secondaryAuth">The second password of <c>SecondaryAuth.xml</c>.</param>
    /// <param name="packetDebug">The packet-debug switches of <c>Development.ini</c>.</param>
    /// <param name="enchant">The enchant blacklist and the over-enchant switch of <c>Player.ini</c>.</param>
    /// <param name="learn">The skill-learning switch of <c>Player.ini</c>.</param>
    public static IServiceCollection AddGameClients(
        this IServiceCollection services,
        GameClientConfig config,
        NetworkConfig network,
        CharacterCreationConfig creation,
        SandboxConfig sandbox,
        Func<IdAllocator?> objectIds,
        FloodProtectorsConfig flood,
        SecondaryAuthConfig secondaryAuth,
        PacketDebugSettings packetDebug,
        EnchantSettings enchant,
        SkillLearnSettings? learn = null)
    {
        services.AddSingleton(config);
        services.AddSingleton(flood);
        services.AddSingleton(secondaryAuth);
        services.AddSingleton(packetDebug);
        services.AddSingleton<ISecondaryAuthStore, MySqlSecondaryAuthStore>();
        services.AddSingleton<ICharacterStore, MySqlCharacterStore>();
        services.AddSingleton(provider => new CharacterList(
            provider.GetRequiredService<ICharacterStore>(),
            provider.GetRequiredService<TimeProvider>(),
            config.DeleteCharAfterDays));
        services.AddSingleton(provider => new CharacterCreation(
            provider.GetRequiredService<ICharacterStore>(),
            config.MaxCharactersPerAccount,
            creation,
            provider.GetRequiredService<GameData>(),
            sandbox,
            provider.GetRequiredService<TimeProvider>(),
            objectIds,
            provider.GetRequiredService<ILogger<CharacterCreation>>()));
        services.AddSingleton(provider => new CharacterLoader(
            provider.GetRequiredService<ICharacterStore>(),
            provider.GetRequiredService<GameData>(),
            provider.GetRequiredService<WorldRegistry>(),
            () => (objectIds() ?? throw new InvalidOperationException("The object id allocator is not ready.")).GetNextId(),
            learn));
        services.AddSingleton<GameAuthentication>();
        services.AddSingleton<IgnoredPacketLog>();
        services.AddSingleton(provider =>
        {
            var clock = provider.GetRequiredService<GameTimeTaskManager>();
            return new GameClientServices(
                config,
                provider.GetRequiredService<ILoginLink>(),
                provider.GetRequiredService<GameAuthentication>(),
                provider.GetRequiredService<IgnoredPacketLog>(),
                provider.GetRequiredService<CharacterList>(),
                provider.GetRequiredService<CharacterCreation>(),
                provider.GetRequiredService<CharacterLoader>(),
                sandbox,
                provider.GetRequiredService<GameData>(),
                provider.GetRequiredService<TimeProvider>(),
                () => clock.GameTime,
                provider.GetRequiredService<Administration.AdminCommandHandler>(),
                provider.GetRequiredService<Administration.VoicedCommandHandler>(),
                flood,
                secondaryAuth,
                provider.GetRequiredService<ISecondaryAuthStore>(),
                packetDebug,
                () => clock.GameTicks,
                provider.GetRequiredService<HandlerRegistries>(),
                enchant,
                provider.GetRequiredService<PlayerAiTaskManager>());
        });
        services.AddSingleton(provider => new GameClientHost(
            config,
            network,
            provider.GetRequiredService<GameClientServices>(),
            provider.GetRequiredService<ILoggerFactory>(),
            provider.GetRequiredService<IHostApplicationLifetime>(),
            provider.GetRequiredService<ILogger<GameClientHost>>()));
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<GameClientHost>());
        return services;
    }
}
