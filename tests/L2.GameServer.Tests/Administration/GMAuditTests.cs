using FluentAssertions;
using L2.GameServer.Administration;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>
/// The GM audit: one file per game master, the reference's five-field line, the illegal characters of a name replaced, and the append.
/// </summary>
public sealed class GMAuditTests
{
    [Fact]
    public void A_command_is_written_in_the_reference_format_and_appended_to_the_game_masters_file()
    {
        var root = TemporaryDirectory();
        try
        {
            var audit = new GMAudit(root);

            var path = audit.LogAction("Admin", "admin_spawn", target: "20583", parameters: "20583 2");
            audit.LogAction("Admin", "admin_kill", target: "Mob", parameters: "Mob");

            audit.DirectoryPath.Should().Be(Path.Combine(root, "GMAudit"));
            Path.GetFileName(path).Should().Be("Admin.txt");
            var lines = File.ReadAllLines(path);
            lines.Should().HaveCount(2);
            lines[0].Should().Match("*Admin>admin_spawn>20583>20583 2");
            lines[1].Should().Match("*Admin>admin_kill>Mob>Mob");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void The_illegal_characters_of_a_name_are_replaced_and_each_name_has_its_own_file()
    {
        var root = TemporaryDirectory();
        try
        {
            var audit = new GMAudit(root);

            var path = audit.LogAction("a/b:c|d", "admin_heal");

            Path.GetFileName(path).Should().Be("a_b_c_d.txt");
            File.ReadAllText(path).Should().Contain(">a/b:c|d>admin_heal>>");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string TemporaryDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "l2-gmaudit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }
}
