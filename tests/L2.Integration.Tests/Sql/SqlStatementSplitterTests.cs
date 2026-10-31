using System.Text.RegularExpressions;
using FluentAssertions;
using L2.Tools.DbInstaller.Install;
using L2.Tools.DbInstaller.Sql;
using Xunit;

namespace L2.Integration.Tests.Sql;

public sealed class SqlStatementSplitterTests
{
    // Comments are replaced by a space, so runs of blanks differ from the source. Only the words matter here.
    private static List<string> Normalise(IReadOnlyList<string> statements) =>
        statements.Select(statement => Regex.Replace(statement, @"\s+", " ")).ToList();

    [Fact]
    public void Splits_on_semicolons_and_drops_blank_statements()
    {
        var statements = SqlStatementSplitter.Split("SELECT 1;\n\n  ;\nSELECT 2;");

        statements.Should().Equal("SELECT 1", "SELECT 2");
    }

    [Fact]
    public void Keeps_semicolons_inside_string_literals()
    {
        var statements = SqlStatementSplitter.Split("INSERT INTO t VALUES ('14;0;0;12;00'); SELECT 1;");

        statements.Should().HaveCount(2);
        statements[0].Should().Be("INSERT INTO t VALUES ('14;0;0;12;00')");
    }

    [Fact]
    public void Honours_backslash_and_doubled_quote_escapes()
    {
        var statements = SqlStatementSplitter.Split(@"INSERT INTO t VALUES ('it\'s; here', 'say ''hi;'' ok'); SELECT 1;");

        statements.Should().HaveCount(2);
        statements[0].Should().Be(@"INSERT INTO t VALUES ('it\'s; here', 'say ''hi;'' ok')");
    }

    [Fact]
    public void Keeps_semicolons_inside_backtick_identifiers()
    {
        var statements = SqlStatementSplitter.Split("CREATE TABLE `a;b` (x INT); SELECT 1;");

        statements.Should().HaveCount(2);
    }

    [Fact]
    public void Removes_dash_hash_and_block_comments()
    {
        var script = """
            -- a line comment; with a semicolon
            SELECT 1 -- trailing; comment
            ;
            # hash comment; here
            SELECT /* inline; comment */ 2;
            """;

        Normalise(SqlStatementSplitter.Split(script)).Should().Equal("SELECT 1", "SELECT 2");
    }

    [Fact]
    public void A_dash_pair_without_a_following_space_is_arithmetic_not_a_comment()
    {
        SqlStatementSplitter.Split("SELECT 5--3;").Should().Equal("SELECT 5--3");
    }

    [Fact]
    public void Keeps_executable_comments()
    {
        SqlStatementSplitter.Split("/*!40101 SET NAMES utf8mb4 */;").Should().Equal("/*!40101 SET NAMES utf8mb4 */");
    }

    [Fact]
    public void Keeps_a_final_statement_without_a_terminator()
    {
        SqlStatementSplitter.Split("SELECT 1;\nSELECT 2").Should().Equal("SELECT 1", "SELECT 2");
    }

    [Fact]
    public void Unterminated_string_is_an_error_not_a_silent_truncation()
    {
        var act = () => SqlStatementSplitter.Split("INSERT INTO t VALUES ('oops);");

        act.Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("CREATE TABLE `x` (a INT)", SqlStatementKind.Create)]
    [InlineData("create index i on t (a)", SqlStatementKind.Create)]
    [InlineData("DROP TABLE IF EXISTS `x`", SqlStatementKind.Drop)]
    [InlineData("INSERT IGNORE INTO t VALUES (1)", SqlStatementKind.Data)]
    [InlineData("REPLACE INTO t VALUES (1)", SqlStatementKind.Data)]
    [InlineData("SET NAMES utf8mb4", SqlStatementKind.Other)]
    public void Classifies_statements_by_their_leading_keyword(string statement, SqlStatementKind expected)
    {
        SqlStatementClassifier.Classify(statement).Should().Be(expected);
    }

    [Fact]
    public void Parses_index_table_and_name_with_or_without_backticks_and_uniqueness()
    {
        SqlStatementClassifier.TryParseIndex("CREATE UNIQUE INDEX `uq_name` ON `accounts` (login)", out var table, out var index)
            .Should().BeTrue();

        table.Should().Be("accounts");
        index.Should().Be("uq_name");
    }
}
