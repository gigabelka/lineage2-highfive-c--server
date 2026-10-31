using FluentAssertions;
using L2.GameServer.Data;
using Xunit;

namespace L2.GameServer.Tests.Data;

public sealed class PlayerLevelUpsTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("l2-level-ups-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void The_gains_of_each_level_are_read_in_single_precision_as_the_reference_stores_them()
    {
        Write("StartingClass/Fighter.xml", Template(0, Level(1, "80.0", "30.0", "64.0"), Level(2, "92.74", "35.46", "74.192")));

        var levels = PlayerLevelUps.Load(_directory);

        levels.Get(0, 1).Should().Be(new LevelUpGain(80.0f, 30.0f, 64.0f));
        levels.Get(0, 2).Should().Be(new LevelUpGain((float)92.74, (float)35.46, (float)74.192));
    }

    [Fact]
    public void A_level_with_no_row_is_refused_at_load_because_every_level_from_one_is_needed()
    {
        Write("StartingClass/Fighter.xml", Template(0, Level(1, "80.0", "30.0", "64.0"), Level(3, "105.0", "40.0", "84.0")));

        Action load = () => PlayerLevelUps.Load(_directory);

        load.Should().Throw<InvalidDataException>().WithMessage("*level 2 has no row*");
    }

    [Fact]
    public void A_repeated_level_is_refused_at_load()
    {
        Write("StartingClass/Fighter.xml", Template(0, Level(1, "80.0", "30.0", "64.0"), Level(1, "81.0", "31.0", "65.0")));

        Action load = () => PlayerLevelUps.Load(_directory);

        load.Should().Throw<InvalidDataException>().WithMessage("*level 1 is repeated*");
    }

    [Fact]
    public void A_template_with_no_level_up_block_is_refused_at_load()
    {
        Write("StartingClass/Fighter.xml", "<list><classId>0</classId></list>");

        Action load = () => PlayerLevelUps.Load(_directory);

        load.Should().Throw<InvalidDataException>().WithMessage("*no lvlUpgainData block*");
    }

    [Fact]
    public void Two_templates_for_one_class_are_refused_at_load()
    {
        Write("StartingClass/Fighter.xml", Template(0, Level(1, "80.0", "30.0", "64.0")));
        Write("Other/Fighter.xml", Template(0, Level(1, "80.0", "30.0", "64.0")));

        Action load = () => PlayerLevelUps.Load(_directory);

        load.Should().Throw<InvalidDataException>().WithMessage("*class 0 is already defined*");
    }

    [Fact]
    public void A_level_that_the_table_does_not_have_is_a_key_error_not_a_zero()
    {
        Write("StartingClass/Fighter.xml", Template(0, Level(1, "80.0", "30.0", "64.0")));
        var levels = PlayerLevelUps.Load(_directory);

        Action get = () => levels.Get(0, 2);
        Action unknownClass = () => levels.Get(99, 1);

        get.Should().Throw<KeyNotFoundException>();
        unknownClass.Should().Throw<KeyNotFoundException>();
    }

    private static string Level(int level, string hp, string mp, string cp) =>
        $"<level val=\"{level}\"><hp>{hp}</hp><mp>{mp}</mp><cp>{cp}</cp></level>";

    private static string Template(int classId, params string[] levels) =>
        $"<list><classId>{classId}</classId><lvlUpgainData>{string.Concat(levels)}</lvlUpgainData></list>";

    private void Write(string relativePath, string text)
    {
        var path = Path.Combine(_directory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
