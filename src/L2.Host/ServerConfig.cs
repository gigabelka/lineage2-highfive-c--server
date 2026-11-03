using L2.Commons.Config;
using L2.GameServer.AI;
using L2.GameServer.Characters;
using L2.GameServer.Clients;
using L2.GameServer.Data;
using L2.GameServer.Groups;
using L2.GameServer.Items;
using L2.GameServer.Link;
using L2.GameServer.Sandbox;
using L2.GameServer.Security;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.World;
using L2.GameServer.Rl;
using L2.GameServer.Zones;
using L2.LoginServer;
using L2.LoginServer.Config;
using L2.Network.Config;
using Microsoft.Extensions.Logging;

namespace L2.Host;

/// <summary>
/// Everything the host reads from the configuration tree before any server starts. Values that differ between the halves are
/// read through their own section: the login half reads <c>[Login]</c> of <c>Network.ini</c>, the game half reads <c>[Game]</c>.
/// The settings of a half are null when the role does not start it.
/// </summary>
public sealed record ServerConfig(
    ServerRole Role,
    string SectionName,
    LogSettings Logging,
    string DatapackRoot,
    DatabaseSettings Database,
    ThreadConfig Threads,
    IdManagerConfig Ids,
    NetworkConfig LoginNetwork,
    NetworkConfig GameNetwork,
    LoginServerSettings? Login,
    GameLinkConfig? GameLink,
    WorldConfig? GameWorld,
    GameClientConfig? GameClient,
    CharacterCreationConfig? GameCreation,
    SandboxConfig? GameSandbox,
    DatapackOptions? GameDatapack,
    ItemSettings? GameItems,
    CombatSettings? GameCombat,
    SkillSettings? GameSkills,
    PartySettings? GameParty,
    ZoneSettings? GameZones,
    AiSettings? GameAi,
    RlBridgeConfig? GameBridge,
    FloodProtectorsConfig? GameFlood,
    SecondaryAuthConfig? GameSecondaryAuth,
    PacketDebugSettings? GamePacketDebug,
    EnchantSettings? GameEnchant,
    SkillLearnSettings? GameSkillLearn = null,
    int GameRandomSeed = 0)
{
    /// <summary>Reads the configuration files of <paramref name="configDirectory"/> for <paramref name="role"/>.</summary>
    public static ServerConfig Load(string configDirectory, ServerRole role, ILogger logger)
    {
        var section = role == ServerRole.Login ? "Login" : "Game";
        var shared = IniConfigReader.Load(Path.Combine(configDirectory, "Shared.ini"), logger: logger);
        var database = IniConfigReader.Load(Path.Combine(configDirectory, "Database.ini"), section, logger);
        var threads = IniConfigReader.Load(Path.Combine(configDirectory, "Threads.ini"), section, logger);
        var idManager = IniConfigReader.Load(Path.Combine(configDirectory, "IdManager.ini"), logger: logger);
        var networkPath = Path.Combine(configDirectory, "Network.ini");
        var datapackRoot = shared.GetString("DatapackRoot", ".");
        var linkPort = shared.GetInt("LoginPort", 9014);

        LoginServerSettings? login = null;
        if (role != ServerRole.Game)
        {
            login = new LoginServerSettings(
                LoginServerConfig.From(IniConfigReader.Load(Path.Combine(configDirectory, "LoginServer.ini"), logger: logger), linkPort),
                NetworkConfig.From(IniConfigReader.Load(networkPath, "Login", logger)),
                Path.Combine(datapackRoot, "data", "servername.xml"),
                Path.Combine(configDirectory, "banned_ip.cfg"));
        }

        GameLinkConfig? gameLink = null;
        WorldConfig? gameWorld = null;
        GameClientConfig? gameClient = null;
        CharacterCreationConfig? gameCreation = null;
        SandboxConfig? gameSandbox = null;
        DatapackOptions? gameDatapack = null;
        ItemSettings? gameItems = null;
        CombatSettings? gameCombat = null;
        SkillSettings? gameSkills = null;
        PartySettings? gameParty = null;
        ZoneSettings? gameZones = null;
        AiSettings? gameAi = null;
        RlBridgeConfig? gameBridge = null;
        FloodProtectorsConfig? gameFlood = null;
        SecondaryAuthConfig? gameSecondaryAuth = null;
        PacketDebugSettings? gamePacketDebug = null;
        EnchantSettings? gameEnchant = null;
        SkillLearnSettings? gameSkillLearn = null;
        var gameRandomSeed = 0;
        if (role != ServerRole.Login)
        {
            var general = IniConfigReader.Load(Path.Combine(configDirectory, "General.ini"), logger: logger);
            var gameServer = IniConfigReader.Load(Path.Combine(configDirectory, "GameServer.ini"), logger: logger);
            var player = IniConfigReader.Load(Path.Combine(configDirectory, "Player.ini"), logger: logger);
            var custom = Path.Combine(configDirectory, "Custom");
            gameLink = GameLinkConfig.From(gameServer, general, linkPort, configDirectory);
            gameWorld = WorldConfig.From(general);
            gameClient = GameClientConfig.From(gameServer, player);
            gameCreation = CharacterCreationConfig.From(
                gameServer,
                player,
                IniConfigReader.Load(Path.Combine(custom, "AllowedPlayerRaces.ini"), logger: logger),
                IniConfigReader.Load(Path.Combine(custom, "StartingTitle.ini"), logger: logger));
            gameSandbox = SandboxConfig.From(IniConfigReader.Load(Path.Combine(custom, "Sandbox.ini"), logger: logger));
            gameDatapack = DatapackOptions.From(general);
            gameCombat = CombatSettings.From(
                player,
                IniConfigReader.Load(Path.Combine(configDirectory, "NPC.ini"), logger: logger),
                general,
                IniConfigReader.Load(Path.Combine(custom, "ClassBalance.ini"), logger: logger));
            gameSkills = SkillSettings.From(player);
            var rates = IniConfigReader.Load(Path.Combine(configDirectory, "Rates.ini"), logger: logger);
            gameParty = PartySettings.From(player, rates);
            gameItems = ItemSettings.From(rates, player, general);
            gameZones = ZoneSettings.From(general);
            gameAi = AiSettings.From(IniConfigReader.Load(Path.Combine(configDirectory, "NPC.ini"), logger: logger));
            gameBridge = RlBridgeConfig.From(IniConfigReader.Load(Path.Combine(custom, "RlBridge.ini"), logger: logger));
            gameFlood = FloodProtectorsConfig.From(IniConfigReader.Load(Path.Combine(configDirectory, "FloodProtector.ini"), logger: logger));
            gameSecondaryAuth = SecondaryAuthConfig.Load(configDirectory);
            var development = IniConfigReader.Load(Path.Combine(configDirectory, "Development.ini"), logger: logger);
            gamePacketDebug = PacketDebugSettings.From(development);
            gameRandomSeed = development.GetInt("RandomSeed", 0);
            gameEnchant = EnchantSettings.From(player);
            gameSkillLearn = SkillLearnSettings.From(player);
        }

        return new ServerConfig(
            role,
            section,
            LogSettings.From(shared),
            datapackRoot,
            DatabaseSettings.From(database),
            ThreadConfig.From(threads),
            IdManagerConfig.From(idManager),
            NetworkConfig.From(IniConfigReader.Load(networkPath, "Login", logger)),
            NetworkConfig.From(IniConfigReader.Load(networkPath, "Game", logger)),
            login,
            gameLink,
            gameWorld,
            gameClient,
            gameCreation,
            gameSandbox,
            gameDatapack,
            gameItems,
            gameCombat,
            gameSkills,
            gameParty,
            gameZones,
            gameAi,
            gameBridge,
            gameFlood,
            gameSecondaryAuth,
            gamePacketDebug,
            gameEnchant,
            gameSkillLearn,
            gameRandomSeed);
    }
}

/// <summary>Logging options from <c>Shared.ini</c>.</summary>
public sealed record LogSettings(Serilog.Events.LogEventLevel Level, string Directory)
{
    public static LogSettings From(IniConfigReader shared) => new(
        Level: ParseLevel(shared.GetString("LogLevel", "Information")),
        Directory: shared.GetString("LogDirectory", "log"));

    private static Serilog.Events.LogEventLevel ParseLevel(string value) => value switch
    {
        "Trace" => Serilog.Events.LogEventLevel.Verbose,
        "Debug" => Serilog.Events.LogEventLevel.Debug,
        "Information" => Serilog.Events.LogEventLevel.Information,
        "Warning" => Serilog.Events.LogEventLevel.Warning,
        "Error" => Serilog.Events.LogEventLevel.Error,
        "Critical" => Serilog.Events.LogEventLevel.Fatal,
        _ => Serilog.Events.LogEventLevel.Information,
    };
}
