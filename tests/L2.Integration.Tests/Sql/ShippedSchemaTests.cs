using FluentAssertions;
using L2.Integration.Tests.Support;
using L2.Tools.DbInstaller.Install;
using L2.Tools.DbInstaller.Sql;
using Xunit;

namespace L2.Integration.Tests.Sql;

/// <summary>
/// Reads every shipped schema file and checks the statement inventory. These counts were taken
/// from the reference installer's SQL; if they change, the schema changed and this test says so.
/// </summary>
public sealed class ShippedSchemaTests
{
    private static readonly string[] Folders = ["login", "game"];

    [Fact]
    public void Shipped_schema_has_the_expected_statement_inventory()
    {
        var kinds = AllStatements().GroupBy(statement => statement.Kind).ToDictionary(group => group.Key, group => group.Count());

        kinds.GetValueOrDefault(SqlStatementKind.Drop).Should().Be(18, "DROP TABLE IF EXISTS in 18 files");
        kinds.GetValueOrDefault(SqlStatementKind.Data).Should().Be(42, "INSERT / REPLACE seed rows");
        kinds.GetValueOrDefault(SqlStatementKind.Create).Should().Be(116 + 10, "116 CREATE TABLE and 10 CREATE INDEX");
    }

    [Fact]
    public void Shipped_schema_has_one_create_table_per_file_and_116_tables()
    {
        var tables = AllStatements()
            .Where(statement => statement.Text.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase))
            .ToList();

        tables.Should().HaveCount(116);
        tables.Select(statement => statement.File).Distinct().Should().HaveCount(116);
    }

    [Fact]
    public void Every_shipped_file_splits_without_leftover_comment_text()
    {
        foreach (var statement in AllStatements())
        {
            statement.Text.Should().Be(statement.Text.Trim(), "statements carry no outer whitespace");
            statement.Text.Should().NotStartWith("--");
            statement.Text.Should().NotStartWith("#");
        }
    }

    private static IEnumerable<(string File, string Text, SqlStatementKind Kind)> AllStatements()
    {
        foreach (var folder in Folders)
        {
            foreach (var file in Directory.GetFiles(Path.Combine(ShippedSchema.Directory, folder), "*.sql"))
            {
                foreach (var text in SqlStatementSplitter.Split(File.ReadAllText(file)))
                {
                    yield return (file, text, SqlStatementClassifier.Classify(text));
                }
            }
        }
    }
}
