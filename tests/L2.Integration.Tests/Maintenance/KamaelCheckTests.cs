using FluentAssertions;
using L2.Integration.Tests.Support;
using L2.Tools.DbInstaller.Maintenance;
using Xunit;

namespace L2.Integration.Tests.Maintenance;

public sealed class KamaelCheckTests
{
    [SkippableFact]
    public async Task Counts_characters_and_subclass_rows_on_removed_classes()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync("""
            INSERT INTO characters (account_name, charId, char_name, classid, base_class) VALUES
              ('acc', 1001, 'Kamael', 125, 0),
              ('acc', 1002, 'Subbed', 1, 136),
              ('acc', 1003, 'Human', 1, 0);
            INSERT INTO character_subclasses (charId, class_id, exp, sp, level, class_index)
              VALUES (1003, 130, 0, 0, 40, 1);
            """);

        await using var connection = await schema.OpenAsync();
        var counts = await KamaelCheck.CountAsync(connection);

        counts.Characters.Should().Be(2, "one row by class id and one by base class");
        counts.Subclasses.Should().Be(1);
        counts.Total.Should().Be(3);
    }

    [SkippableFact]
    public async Task A_clean_database_reports_zero()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();

        await using var connection = await schema.OpenAsync();
        var counts = await KamaelCheck.CountAsync(connection);

        counts.Total.Should().Be(0);
    }
}
