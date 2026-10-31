using FluentAssertions;
using L2.GameServer.Data;
using Xunit;

namespace L2.GameServer.Tests.Data;

public sealed class PlayerTemplatesTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("l2-templates-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void The_six_base_attributes_are_read_from_the_static_block()
    {
        Write("StartingClass/DarkFighter.xml", Template(31, str: 41, dex: 34, con: 32, intelligence: 25, wit: 12, men: 26));

        var templates = PlayerTemplates.Load(_directory);

        templates.Find(31).Should().Be(new PlayerTemplate(
            31,
            Strength: 41,
            Dexterity: 34,
            Constitution: 32,
            Intelligence: 25,
            Wittiness: 12,
            Mentality: 26,
            Walk: 85,
            Run: 122,
            SwimWalk: 50,
            SwimRun: 50,
            CollisionMale: new Collision(7.5, 24),
            CollisionFemale: new Collision(7.0, 23.5)));
    }

    [Fact]
    public void Templates_in_every_subdirectory_are_loaded()
    {
        Write("StartingClass/HumanFighter.xml", Template(0, str: 40, dex: 30, con: 33, intelligence: 21, wit: 11, men: 30));
        Write("1stClass/Warrior.xml", Template(1, str: 42, dex: 31, con: 34, intelligence: 22, wit: 12, men: 31));

        var templates = PlayerTemplates.Load(_directory);

        templates.Count.Should().Be(2);
        templates.Find(1).Should().NotBeNull("the first-class templates are read too");
    }

    [Fact]
    public void A_class_that_no_file_defines_has_no_template()
    {
        Write("StartingClass/HumanFighter.xml", Template(0, str: 40, dex: 30, con: 33, intelligence: 21, wit: 11, men: 30));

        PlayerTemplates.Load(_directory).Find(99).Should().BeNull();
    }

    [Fact]
    public void Two_files_that_define_the_same_class_are_refused()
    {
        Write("StartingClass/A.xml", Template(0, str: 40, dex: 30, con: 33, intelligence: 21, wit: 11, men: 30));
        Write("StartingClass/B.xml", Template(0, str: 41, dex: 31, con: 34, intelligence: 22, wit: 12, men: 31));

        var act = () => PlayerTemplates.Load(_directory);

        act.Should().Throw<InvalidDataException>().WithMessage("*class 0*");
    }

    [Fact]
    public void A_template_without_its_static_block_is_refused()
    {
        Write("StartingClass/Broken.xml", """<list><classId>0</classId></list>""");

        var act = () => PlayerTemplates.Load(_directory);

        act.Should().Throw<InvalidDataException>().WithMessage("*staticData*");
    }

    private void Write(string relativePath, string xml)
    {
        var path = Path.Combine(_directory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + xml);
    }

    private static string Template(int classId, int str, int dex, int con, int intelligence, int wit, int men) => $"""
        <list>
          <classId>{classId}</classId>
          <staticData>
            <baseINT>{intelligence}</baseINT>
            <baseSTR>{str}</baseSTR>
            <baseCON>{con}</baseCON>
            <baseMEN>{men}</baseMEN>
            <baseDEX>{dex}</baseDEX>
            <baseWIT>{wit}</baseWIT>
            <baseMoveSpd><walk>85</walk><run>122</run><slowSwim>50</slowSwim><fastSwim>50</fastSwim></baseMoveSpd>
            <collisionMale><radius>7.5</radius><height>24</height></collisionMale>
            <collisionFemale><radius>7.0</radius><height>23.5</height></collisionFemale>
          </staticData>
        </list>
        """;
}
