using FluentAssertions;
using L2.Commons.Config;
using L2.Commons.Ids;
using L2.Commons.Scheduling;
using L2.GameServer;
using L2.GameServer.AI;
using L2.GameServer.Data;
using L2.GameServer.Groups;
using L2.GameServer.Items;
using L2.GameServer.Sandbox;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.World;
using L2.GameServer.Zones;
using L2.Integration.Tests.GameServer.Support;
using L2.Integration.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The combat settings and tables as the host builds them: the shipped configuration files read into the settings, and the dependency container that
/// gives the world its tables. The host itself needs the database, so these checks run the same registration without it.
/// </summary>
public sealed class CombatWiringTests
{
    [Fact]
    public void The_shipped_configuration_reads_into_the_combat_settings_with_the_reference_values()
    {
        var config = Path.Combine(RepositoryRoot.Value, "config");
        var settings = CombatSettings.From(
            IniConfigReader.Load(Path.Combine(config, "Player.ini")),
            IniConfigReader.Load(Path.Combine(config, "NPC.ini")),
            IniConfigReader.Load(Path.Combine(config, "General.ini")),
            IniConfigReader.Load(Path.Combine(config, "Custom", "ClassBalance.ini")));

        settings.Rules.HpRegenMultiplier.Should().Be(1.0, "HpRegenMultiplier = 100 in Player.ini");
        settings.Rules.MagicFailures.Should().BeTrue();
        settings.Rules.ShieldBlocks.Should().BeFalse("AltShieldBlocks = False");
        settings.Rules.MaxMCritRate.Should().Be(200, "the reference's default, which Player.ini does not write");
        settings.Rules.NpcDmgPenalty.Should().Equal(0.7f, 0.6f, 0.6f, 0.55f);
        settings.ClassBalance.Multiplier(ClassBalanceKey.PvePhysicalAttackDamageMultipliers, 0).Should().Be(1f, "the shipped table has no entries");
    }

    [Fact]
    public void The_world_is_given_its_combat_tables_by_the_container_from_the_datapack()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IScheduler>(_ => new ThreadedScheduler(new ThreadPoolSizes(2, 2, 2), TimeProvider.System, NullLogger<ThreadedScheduler>.Instance));
        var rules = CombatRules.From(IniConfigReader.Parse(string.Empty), IniConfigReader.Parse(string.Empty), IniConfigReader.Parse(string.Empty));
        var combat = new CombatSettings(rules, ClassBalance.Neutral);
        services.AddGameWorld(
            new WorldConfig(GridsAlwaysOn: false, NeighborTurnOnTime: TimeSpan.FromSeconds(1), NeighborTurnOffTime: TimeSpan.FromSeconds(90)),
            DatapackFixture.Root,
            DatapackOptions.Shipped,
            ItemSettings.Shipped,
            combat,
            SkillSettings.From(IniConfigReader.Parse(string.Empty)),
            PartySettings.From(IniConfigReader.Parse(string.Empty), IniConfigReader.Parse(string.Empty)),
            ZoneSettings.From(IniConfigReader.Parse(string.Empty)),
            new SandboxConfig(new Location(82512, 148649, -3495)),
            AiSettings.From(IniConfigReader.Parse(string.Empty)),
            () => new IdAllocator(new IdManagerConfig(false, 100_000, 200_000, 1_000, 0.8, 1.5), []));

        using var provider = services.BuildServiceProvider();
        var world = provider.GetRequiredService<WorldRegistry>();

        world.Combat.HitConditions.Back.Should().Be(10, "the datapack's hitConditionBonus.xml");
        world.Combat.StatBonus.Get(BaseStat.Constitution, 33).Should().BeApproximately(1 + 33 / 64.0, 1e-9, "the datapack's statBonus.xml");
        provider.GetRequiredService<GameData>().Templates.Find(0).Should().NotBeNull("the same datapack serves the templates");
    }
}
