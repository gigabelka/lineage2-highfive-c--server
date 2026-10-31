using L2.Commons.Config;
using L2.Network.Config;
using Microsoft.Extensions.Logging;

namespace L2.Host;

/// <summary>
/// Everything the host reads from the configuration tree before any server starts. Values that
/// differ between the halves are read through the section that the role selects.
/// </summary>
public sealed record ServerConfig(
    ServerRole Role,
    string SectionName,
    LogSettings Logging,
    string DatapackRoot,
    DatabaseSettings Database,
    ThreadConfig Threads,
    IdManagerConfig Ids,
    NetworkConfig Network)
{
    /// <summary>Reads the configuration files of <paramref name="configDirectory"/> for <paramref name="role"/>.</summary>
    public static ServerConfig Load(string configDirectory, ServerRole role, ILogger logger)
    {
        var section = role == ServerRole.Login ? "Login" : "Game";
        var shared = IniConfigReader.Load(Path.Combine(configDirectory, "Shared.ini"), logger: logger);
        var database = IniConfigReader.Load(Path.Combine(configDirectory, "Database.ini"), section, logger);
        var threads = IniConfigReader.Load(Path.Combine(configDirectory, "Threads.ini"), section, logger);
        var idManager = IniConfigReader.Load(Path.Combine(configDirectory, "IdManager.ini"), logger: logger);
        var network = IniConfigReader.Load(Path.Combine(configDirectory, "Network.ini"), section, logger);

        return new ServerConfig(
            role,
            section,
            LogSettings.From(shared),
            shared.GetString("DatapackRoot", "."),
            DatabaseSettings.From(database),
            ThreadConfig.From(threads),
            IdManagerConfig.From(idManager),
            NetworkConfig.From(network));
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
