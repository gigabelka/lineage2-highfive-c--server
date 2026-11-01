using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Security;
using L2.GameServer.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.GameServer.Tests.Security;

/// <summary>
/// The flood protector: one request per interval, the game master's immunity, the punishment at its limit, and the settings of the shipped file.
/// </summary>
public sealed class FloodProtectorTests
{
    [Fact]
    public void One_request_is_allowed_per_interval_and_the_next_is_refused_until_the_interval_passes()
    {
        var client = new FakeClient();
        var tick = 100;
        var action = Action(client, new FloodProtectorSettings("TestFloodProtector", ProtectionInterval: 10, LogFlooding: false, PunishmentLimit: 0, FloodPunishment.None, TimeSpan.Zero), () => tick);

        action.CanPerformAction().Should().BeTrue("the first request of the interval");
        tick = 105;
        action.CanPerformAction().Should().BeFalse("the interval has not passed");
        tick = 110;
        action.CanPerformAction().Should().BeTrue("the interval has passed");
        tick = 111;
        action.CanPerformAction().Should().BeFalse();
    }

    [Fact]
    public void A_zero_interval_allows_every_request()
    {
        var client = new FakeClient();
        var action = Action(client, new FloodProtectorSettings("TestFloodProtector", 0, false, 0, FloodPunishment.None, TimeSpan.Zero), () => 100);

        for (var index = 0; index < 5; index++)
        {
            action.CanPerformAction().Should().BeTrue();
        }
    }

    [Fact]
    public void A_game_master_is_never_refused_and_is_never_punished()
    {
        var client = new FakeClient { IsGameMaster = true };
        var action = Action(client, new FloodProtectorSettings("TestFloodProtector", 10, false, PunishmentLimit: 1, FloodPunishment.Kick, TimeSpan.Zero), () => 100);

        for (var index = 0; index < 5; index++)
        {
            action.CanPerformAction().Should().BeTrue();
        }

        client.Kicks.Should().Be(0);
    }

    [Fact]
    public void The_punishment_kicks_the_client_when_the_limit_of_refused_requests_is_reached()
    {
        var client = new FakeClient();
        var action = Action(client, new FloodProtectorSettings("TestFloodProtector", 10, false, PunishmentLimit: 2, FloodPunishment.Kick, TimeSpan.Zero), () => 100);

        action.CanPerformAction().Should().BeTrue();
        action.CanPerformAction().Should().BeFalse("the first refused request");
        client.Kicks.Should().Be(0);
        action.CanPerformAction().Should().BeFalse("the second refused request reaches the limit");

        client.Kicks.Should().Be(1);
    }

    [Fact]
    public void The_ban_punishment_passes_the_configured_duration()
    {
        var client = new FakeClient();
        var action = Action(
            client,
            new FloodProtectorSettings("TestFloodProtector", 10, false, PunishmentLimit: 1, FloodPunishment.Ban, TimeSpan.FromMinutes(30)),
            () => 100);

        action.CanPerformAction();
        action.CanPerformAction();

        client.Bans.Should().Equal(TimeSpan.FromMinutes(30));
    }

    [Fact]
    public void The_jail_punishment_kicks_because_the_port_has_no_jail()
    {
        var client = new FakeClient();
        var action = Action(client, new FloodProtectorSettings("TestFloodProtector", 10, false, PunishmentLimit: 1, FloodPunishment.Jail, TimeSpan.Zero), () => 100);

        action.CanPerformAction();
        action.CanPerformAction();

        client.Kicks.Should().Be(1);
        client.Bans.Should().BeEmpty();
    }

    [Fact]
    public void The_flooding_is_logged_once_per_interval_when_the_switch_is_on()
    {
        var logger = new RecordingLogger<FloodProtectorAction>();
        var client = new FakeClient();
        var action = new FloodProtectorAction(
            client,
            new FloodProtectorSettings("TestFloodProtector", 10, LogFlooding: true, PunishmentLimit: 0, FloodPunishment.None, TimeSpan.Zero),
            () => 100,
            logger);

        action.CanPerformAction();
        action.CanPerformAction();
        action.CanPerformAction();

        logger.Messages.Should().ContainSingle().Which.Should().Contain("TestFloodProtector");
    }

    [Fact]
    public void The_shipped_file_gives_the_protectors_its_values()
    {
        var config = FloodProtectorsConfig.From(IniConfigReader.Load(Path.Combine(RepositoryPaths.ConfigDirectory, "FloodProtector.ini")));

        config[FloodProtectorKind.CharacterSelect].ProtectionInterval.Should().Be(30);
        config[FloodProtectorKind.ServerBypass].ProtectionInterval.Should().Be(3);
        config[FloodProtectorKind.UseItem].ProtectionInterval.Should().Be(0);
        config[FloodProtectorKind.RollDice].ProtectionInterval.Should().Be(42);
        config[FloodProtectorKind.CharacterSelect].Punishment.Should().Be(FloodPunishment.None);
        config[FloodProtectorKind.CharacterSelect].Type.Should().Be("CharacterSelectFloodProtector");
    }

    [Fact]
    public void An_unknown_punishment_name_is_none_and_an_absent_file_gives_the_reference_defaults()
    {
        var parsed = FloodProtectorsConfig.From(IniConfigReader.Parse("FloodProtectorServerBypassInterval = 7\nFloodProtectorServerBypassPunishmentType = explode"));
        parsed[FloodProtectorKind.ServerBypass].ProtectionInterval.Should().Be(7);
        parsed[FloodProtectorKind.ServerBypass].Punishment.Should().Be(FloodPunishment.None);

        var absent = FloodProtectorsConfig.From(IniConfigReader.Parse(string.Empty));
        absent[FloodProtectorKind.ServerBypass].ProtectionInterval.Should().Be(5);
        absent[FloodProtectorKind.CharacterSelect].ProtectionInterval.Should().Be(30);
    }

    private static FloodProtectorAction Action(FakeClient client, FloodProtectorSettings settings, Func<int> ticks) =>
        new(client, settings, ticks, NullLogger<FloodProtectorAction>.Instance);

    private sealed class FakeClient : IFloodProtectedClient
    {
        public bool IsGameMaster { get; set; }

        public int Kicks { get; private set; }

        public List<TimeSpan> Bans { get; } = [];

        public string DescribeClient() => "test(1)";

        public void Kick() => Kicks++;

        public void BanAccount(TimeSpan duration) => Bans.Add(duration);
    }
}
