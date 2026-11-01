using FluentAssertions;
using L2.GameServer.Administration;
using L2.GameServer.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>
/// The access data: the level of a character, the child chain that lets a higher level run a lower level's command, the refusal of a command that no row
/// declares, and the loader of the two files the host reads.
/// </summary>
public sealed class AdminDataTests
{
    [Fact]
    public void A_level_may_run_the_command_of_its_own_level()
    {
        var data = Data();

        data.HasAccess("admin_help", 30).Should().BeTrue();
        data.HasAccess("admin_help", 0).Should().BeFalse("an ordinary player has no administrative command");
    }

    [Fact]
    public void A_level_reaches_a_command_through_its_child_chain()
    {
        var data = Data();

        data.HasAccess("admin_help", 70).Should().BeTrue("70 inherits 30 through 70 -> 30");
        data.HasAccess("admin_help", 100).Should().BeTrue("100 inherits 70, and 70 inherits 30");
        data.HasAccess("admin_spawn", 70).Should().BeFalse("70 does not reach the level 100 command");
    }

    [Fact]
    public void A_command_with_no_declared_right_is_refused_even_for_the_master()
    {
        var data = Data();

        data.HasAccess("admin_undeclared", 100).Should().BeFalse();
        data.RequireConfirm("admin_undeclared").Should().BeFalse();
    }

    [Fact]
    public void A_level_the_file_does_not_declare_reads_as_an_ordinary_player()
    {
        var data = Data();

        var level = data.GetAccessLevel(55);

        level.Level.Should().Be(0);
        level.IsGm.Should().BeFalse();
        data.GetAccessLevel(-1).Level.Should().Be(-1, "the banned level is declared by the file");
    }

    [Fact]
    public void A_command_that_asks_for_a_confirmation_reports_it()
    {
        Data().RequireConfirm("admin_spawn").Should().BeTrue();
        Data().RequireConfirm("admin_help").Should().BeFalse();
    }

    [Fact]
    public void A_cycle_of_child_levels_is_not_followed_forever()
    {
        var data = new AdminData(
        [
            Level(30, child: 40, isGm: true),
            Level(40, child: 30, isGm: true),
            Level(100, isGm: true),
        ],
        [new AdminCommandRight("admin_help", "help", 100, false)]);

        data.HasAccess("admin_help", 30).Should().BeFalse();
        data.HasAccess("admin_help", 40).Should().BeFalse();
    }

    [Fact]
    public void The_loader_reads_the_shipped_files()
    {
        var data = AdminData.Load(RepositoryPaths.ConfigDirectory, NullLogger<AdminData>.Instance);

        data.Levels.Should().HaveCount(10, "AccessLevels.xml declares the ten levels of the reference");
        data.Levels.Keys.Should().BeEquivalentTo([-1, 0, 10, 20, 30, 40, 50, 60, 70, 100]);
        data.MasterLevel.Level.Should().Be(100);
        data.MasterLevel.IsGm.Should().BeTrue();
        data.Rights.Should().NotBeEmpty();
        data.Rights.Values.Should().OnlyContain(right => data.Levels.ContainsKey(right.AccessLevel));
        data.Rights.Keys.Should().OnlyContain(command => command.StartsWith("admin_", StringComparison.Ordinal));
    }

    [Fact]
    public void The_loader_can_read_the_files_again()
    {
        var data = AdminData.Load(RepositoryPaths.ConfigDirectory, NullLogger<AdminData>.Instance);
        var levels = data.Levels.Count;
        var commands = data.Rights.Count;

        data.Reload();

        data.Levels.Should().HaveCount(levels);
        data.Rights.Should().HaveCount(commands);
    }

    [Fact]
    public void A_level_declared_twice_is_refused()
    {
        var act = () => new AdminData(
            [Level(0), Level(0)],
            []);

        act.Should().Throw<InvalidDataException>().WithMessage("*0*");
    }

    [Fact]
    public void A_command_declared_twice_is_refused()
    {
        var act = () => new AdminData(
            [Level(0)],
            [new AdminCommandRight("admin_help", "one", 0, false), new AdminCommandRight("admin_help", "two", 0, false)]);

        act.Should().Throw<InvalidDataException>().WithMessage("*admin_help*");
    }

    private static AdminData Data() => new(
    [
        Level(0),
        Level(30, isGm: true),
        Level(70, child: 30, isGm: true),
        Level(100, child: 70, isGm: true),
        Level(-1, name: "Banned"),
    ],
    [
        new AdminCommandRight("admin_help", "Help.", 30, false),
        new AdminCommandRight("admin_spawn", "Spawn.", 100, true),
    ]);

    private static AccessLevel Level(int level, int child = 0, bool isGm = false, string name = "Level") => new(
        level,
        name,
        NameColor: 0xFFFFFF,
        TitleColor: 0xFFFFFF,
        child,
        isGm,
        AllowPeaceAttack: false,
        AllowFixedRes: false,
        AllowTransaction: true,
        AllowAltG: false,
        GiveDamage: true,
        TakeAggro: true,
        GainExp: true);
}
