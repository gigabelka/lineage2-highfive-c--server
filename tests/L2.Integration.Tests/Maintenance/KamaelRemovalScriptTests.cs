using FluentAssertions;
using L2.Integration.Tests.Support;
using L2.Tools.DbInstaller.Maintenance;
using L2.Tools.DbInstaller.Sql;
using MySqlConnector;
using Xunit;

namespace L2.Integration.Tests.Maintenance;

public sealed class KamaelRemovalScriptTests
{
    [SkippableFact]
    public async Task Operator_script_removes_removed_class_characters_and_leaves_the_rest()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync("""
            INSERT INTO characters (account_name, charId, char_name, classid, base_class) VALUES
              ('acc', 2001, 'KamaelMain', 125, 0),
              ('acc', 2002, 'KamaelBase', 1, 136),
              ('acc', 2003, 'Human', 1, 0);
            INSERT INTO character_subclasses (charId, class_id, exp, sp, level, class_index) VALUES
              (2003, 130, 0, 0, 40, 1),
              (2003, 2, 0, 0, 40, 2);
            """);

        await RunScriptAsync(schema);

        (await schema.ScalarAsync("SELECT COUNT(*) FROM characters")).Should().Be(1);
        (await schema.ScalarAsync("SELECT charId FROM characters")).Should().Be(2003);
        (await schema.ScalarAsync("SELECT COUNT(*) FROM character_subclasses WHERE class_id BETWEEN 123 AND 136")).Should().Be(0);
        (await schema.ScalarAsync("SELECT COUNT(*) FROM character_subclasses WHERE charId = 2003")).Should().Be(1, "the human keeps the ordinary subclass");
    }

    [SkippableFact]
    public async Task After_the_script_the_preflight_reports_zero()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync("INSERT INTO characters (account_name, charId, char_name, classid) VALUES ('acc', 2010, 'K', 130)");

        await RunScriptAsync(schema);

        await using var connection = await schema.OpenAsync();
        (await KamaelCheck.CountAsync(connection)).Total.Should().Be(0);
    }

    private static async Task RunScriptAsync(TemporarySchema schema)
    {
        var path = Path.Combine(ShippedSchema.Directory, "maintenance", "kamael-remove-characters.sql");
        foreach (var statement in SqlStatementSplitter.Split(await File.ReadAllTextAsync(path)))
        {
            await schema.ExecuteAsync(statement);
        }
    }
}
