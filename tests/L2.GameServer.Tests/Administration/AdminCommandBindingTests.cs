using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Administration;
using L2.GameServer.Skills.Targets;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>
/// The binding the plan asks for, in both directions: every command a handler serves has a right in <c>config/AdminCommands.xml</c>, and every right has a
/// handler. The test builds the tables the registration builds, from the real handler classes and the real configuration files.
/// </summary>
public sealed class AdminCommandBindingTests
{
    [Fact]
    public void Every_implemented_command_has_a_declared_right_and_every_declared_right_has_a_handler()
    {
        using var fixture = AdminFixture.Create();

        var declared = DeclaredCommands();
        var implemented = fixture.Registries.Admin.Table.Keys;

        implemented.Should().BeEquivalentTo(declared, "a right without a handler, or a handler without a right, is drift");
        fixture.AdminData.Rights.Keys.Should().BeEquivalentTo(declared);
    }

    [Fact]
    public void Every_right_names_a_level_the_access_file_declares()
    {
        using var fixture = AdminFixture.Create();

        fixture.AdminData.Rights.Values.Should().OnlyContain(right => fixture.AdminData.HasAccessLevel(right.AccessLevel));
    }

    [Fact]
    public void Every_command_name_has_the_admin_prefix_and_a_non_empty_description_and_key_list()
    {
        using var fixture = AdminFixture.Create();

        fixture.Registries.Admin.Table.Keys.Should().OnlyContain(command => command.StartsWith("admin_", StringComparison.Ordinal));
        fixture.AdminData.Rights.Values.Should().OnlyContain(right => right.Command.StartsWith("admin_", StringComparison.Ordinal));
        fixture.AdminData.Rights.Values.Should().OnlyContain(right => right.Description.Length > 0);
        fixture.Registries.Admin.Handlers.Should().OnlyContain(handler => handler.Keys.Count > 0);
    }

    [Fact]
    public void The_target_registry_holds_the_thirty_four_handlers_of_m6c()
    {
        using var fixture = AdminFixture.Create();

        fixture.Registries.Target.Count.Should().Be(TargetHandlers.Count);
        fixture.Registries.Target.Count.Should().Be(34);
    }

    [Fact]
    public void The_access_file_declares_the_ten_levels_of_the_reference()
    {
        using var fixture = AdminFixture.Create();
        var declared = XDocument.Load(Path.Combine(RepositoryPaths.ConfigDirectory, "AccessLevels.xml"))
            .Root!
            .Elements("access")
            .Select(element => (int)element.Attribute("level")!)
            .ToHashSet();

        fixture.AdminData.Levels.Keys.Should().BeEquivalentTo(declared);
        declared.Should().HaveCount(10);
    }

    private static HashSet<string> DeclaredCommands() => XDocument
        .Load(Path.Combine(RepositoryPaths.ConfigDirectory, "AdminCommands.xml"))
        .Root!
        .Elements("admin")
        .Select(element => "admin_" + (string)element.Attribute("command")!)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
