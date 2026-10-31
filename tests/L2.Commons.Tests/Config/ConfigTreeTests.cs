using FluentAssertions;
using L2.Commons.Config;
using L2.Commons.Tests.Support;
using Microsoft.Extensions.Logging;
using Xunit;

namespace L2.Commons.Tests.Config;

/// <summary>Checks the merged <c>config/</c> tree that the server ships with.</summary>
public sealed class ConfigTreeTests
{
    private static string Path(params string[] parts) =>
        System.IO.Path.Combine(new[] { RepositoryPaths.ConfigDirectory }.Concat(parts).ToArray());

    [Fact]
    public void Every_shipped_ini_file_parses_without_warnings()
    {
        var files = Directory.EnumerateFiles(RepositoryPaths.ConfigDirectory, "*.ini", SearchOption.AllDirectories).ToList();
        files.Should().NotBeEmpty();

        foreach (var file in files)
        {
            var logger = new CapturingLogger<IniConfigReader>();
            IniConfigReader.Load(file, logger: logger);

            logger.Warnings.Should().BeEmpty($"{file} should parse cleanly");
        }
    }

    [Fact]
    public void Threads_sizes_differ_per_role()
    {
        var ini = IniConfigReader.Load(Path("Threads.ini"));

        ThreadConfig.From(IniConfigReader.Load(Path("Threads.ini"), section: "Login"))
            .Should().Be(new ThreadConfig(ScheduledThreadPoolSize: 2, InstantThreadPoolSize: 2));
        ThreadConfig.From(IniConfigReader.Load(Path("Threads.ini"), section: "Game"))
            .Should().Be(new ThreadConfig(ScheduledThreadPoolSize: -1, InstantThreadPoolSize: -1));
        ini.Contains("ThreadsForLoading").Should().BeFalse("it lives in the [Game] section only");
    }

    [Fact]
    public void Network_keys_that_differ_between_roles_are_per_role()
    {
        var login = IniConfigReader.Load(Path("Network.ini"), section: "Login");
        var game = IniConfigReader.Load(Path("Network.ini"), section: "Game");

        login.GetBool("DropPackets", true).Should().BeFalse();
        login.GetInt("DropPacketThreshold", 0).Should().Be(250);
        login.GetInt("ThreadPoolSize", 0).Should().Be(4);

        game.GetBool("DropPackets", false).Should().BeTrue();
        game.GetInt("DropPacketThreshold", 0).Should().Be(2500);
        game.GetInt("ThreadPoolSize", -1).Should().Be(0);

        game.GetInt("ShutdownWaitTime", 0).Should().Be(5, "identical keys stay global");
    }

    [Fact]
    public void Database_pool_sizes_differ_per_role()
    {
        var path = Path("Database.ini");

        var login = DatabaseSettings.From(IniConfigReader.Load(path, section: "Login"));
        var game = DatabaseSettings.From(IniConfigReader.Load(path, section: "Game"));

        login.MaximumPoolSize.Should().Be(5);
        login.MinimumPoolSize.Should().Be(2);
        game.MaximumPoolSize.Should().Be(100);
        game.MinimumPoolSize.Should().Be(10);
        game.Database.Should().Be("l2jmobiush5_cs", "the server never runs against the reference schema");
    }

    [Fact]
    public void Shared_port_is_defined_once_and_removed_from_the_role_files()
    {
        IniConfigReader.Load(Path("Shared.ini")).GetInt("LoginPort", 0).Should().Be(9014);

        IniConfigReader.Load(Path("LoginServer.ini")).Contains("LoginPort").Should().BeFalse();
        IniConfigReader.Load(Path("GameServer.ini")).Contains("LoginPort").Should().BeFalse();
        IniConfigReader.Load(Path("LoginServer.ini")).Contains("DatapackRoot").Should().BeFalse();
        IniConfigReader.Load(Path("GameServer.ini")).Contains("DatapackRoot").Should().BeFalse();
    }

    [Fact]
    public void Role_specific_hostnames_keep_their_original_key_names()
    {
        IniConfigReader.Load(Path("LoginServer.ini")).GetString("LoginHostname", string.Empty).Should().Be("127.0.0.1");
        IniConfigReader.Load(Path("GameServer.ini")).GetString("LoginHost", string.Empty).Should().Be("127.0.0.1");
    }

    [Fact]
    public void Kamael_is_not_an_allowed_race()
    {
        IniConfigReader.Load(Path("Custom", "AllowedPlayerRaces.ini")).Contains("AllowKamael").Should().BeFalse();
    }

    [Fact]
    public void Sandbox_start_point_and_trainer_roster_match_the_plan()
    {
        var sandbox = IniConfigReader.Load(Path("Custom", "Sandbox.ini"));

        (sandbox.GetInt("StartX", 0), sandbox.GetInt("StartY", 0), sandbox.GetInt("StartZ", 0))
            .Should().Be((82512, 148649, -3495));
        sandbox.GetIntArray("SpawnRoster", ";", []).Should()
            .Equal(20583, 20584, 20585, 20586, 20587, 22029, 22030);
        sandbox.GetBool("PvpEnabled", true).Should().BeFalse();
    }

    [Fact]
    public void Rl_bridge_keys_are_copied_verbatim_from_the_reference()
    {
        var bridge = IniConfigReader.Load(Path("Custom", "RlBridge.ini"));

        bridge.GetBool("Enabled", false).Should().BeTrue();
        bridge.GetString("BindAddress", string.Empty).Should().Be("127.0.0.1");
        bridge.GetInt("Port", 0).Should().Be(50051);
    }

    [Fact]
    public void Logging_defaults_are_defined_in_shared_ini()
    {
        var shared = IniConfigReader.Load(Path("Shared.ini"));

        shared.GetEnum("LogLevel", LogLevel.Debug).Should().Be(LogLevel.Information);
        shared.GetString("LogDirectory", string.Empty).Should().Be("log");
    }
}
