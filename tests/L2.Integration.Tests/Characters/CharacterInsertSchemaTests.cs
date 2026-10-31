using System.Text.RegularExpressions;
using FluentAssertions;
using L2.GameServer.Characters;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Characters;

/// <summary>
/// The character insert checked against the shipped table, with no database: every column it names exists in <c>characters</c>, every row of its
/// VALUES list has one value per column, and every parameter it uses is a property of <see cref="NewCharacter"/>. A wrong column name is found here
/// rather than at the first creation.
/// </summary>
public sealed partial class CharacterInsertSchemaTests
{
    [Fact]
    public void Every_column_of_the_insert_exists_in_the_shipped_characters_table()
    {
        var table = ShippedCharacterColumns();

        var columns = InsertColumns();

        columns.Should().NotBeEmpty();
        columns.Where(column => !table.Contains(column)).Should().BeEmpty("the columns the insert names must be in sql/game/characters.sql");
    }

    [Fact]
    public void The_insert_gives_one_value_per_column()
    {
        var match = InsertPattern().Match(MySqlCharacterStore.InsertSql);

        match.Success.Should().BeTrue("the insert has a column list and a VALUES list");
        var columns = Split(match.Groups[1].Value);
        var values = Split(match.Groups[2].Value);
        values.Should().HaveCount(columns.Count, "one value for each column");
    }

    [Fact]
    public void Every_parameter_of_the_insert_is_a_property_of_the_new_character()
    {
        var properties = typeof(NewCharacter).GetProperties().Select(property => property.Name).ToHashSet();

        var parameters = ParameterPattern().Matches(MySqlCharacterStore.InsertSql).Select(match => match.Groups[1].Value).Distinct();

        parameters.Should().NotBeEmpty();
        parameters.Where(parameter => !properties.Contains(parameter)).Should().BeEmpty("the store passes these names to the insert");
    }

    private static List<string> InsertColumns() => Split(InsertPattern().Match(MySqlCharacterStore.InsertSql).Groups[1].Value);

    /// <summary>The column names of <c>CREATE TABLE characters</c>: the backquoted name at the start of each column line.</summary>
    private static HashSet<string> ShippedCharacterColumns()
    {
        var path = Path.Combine(ShippedSchema.Directory, "game", "characters.sql");
        var text = File.ReadAllText(path);
        var create = Regex.Match(text, @"CREATE TABLE IF NOT EXISTS `characters` \((.*?)\) DEFAULT CHARSET", RegexOptions.Singleline);
        create.Success.Should().BeTrue("sql/game/characters.sql creates the characters table");
        return Regex.Matches(create.Groups[1].Value, @"^\s+`(\w+)`\s", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value)
            .ToHashSet();
    }

    private static List<string> Split(string list) => list.Split(',').Select(item => item.Trim()).Where(item => item.Length > 0).ToList();

    [GeneratedRegex(@"INSERT INTO characters \(([^)]*)\)\s*VALUES\s*\(([^)]*)\)", RegexOptions.Singleline)]
    private static partial Regex InsertPattern();

    [GeneratedRegex(@"@(\w+)")]
    private static partial Regex ParameterPattern();
}
