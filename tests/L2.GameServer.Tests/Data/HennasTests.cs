using FluentAssertions;
using L2.GameServer.Data;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Data;

/// <summary>The hennas of the trimmed datapack: their attributes, their fees and the classes that may wear them.</summary>
public sealed class HennasTests
{
    private static readonly Lazy<Hennas> Datapack = new(() =>
        Hennas.Load(Path.Combine(RepositoryPaths.DatapackRoot, "data", "stats", "hennaList.xml")));

    [Fact]
    public void The_trimmed_file_holds_the_reference_s_180_hennas()
    {
        Datapack.Value.Count.Should().Be(180);
    }

    [Fact]
    public void The_first_henna_gives_one_strength_for_three_constitution_and_costs_ten_dyes()
    {
        var henna = Datapack.Value.Find(1)!;

        henna.DyeName.Should().Be("dye_s1c3_d");
        henna.DyeItemId.Should().Be(4445);
        henna.Strength.Should().Be(1);
        henna.Constitution.Should().Be(-3);
        (henna.Dexterity, henna.Intelligence, henna.Mentality, henna.Wittiness).Should().Be((0, 0, 0, 0));
        henna.WearCount.Should().Be(10);
        henna.WearFee.Should().Be(37_000);
        henna.CancelCount.Should().Be(5);
        henna.CancelFee.Should().Be(7_400);
        henna.IsAllowedFor(11).Should().BeTrue("the Human Wizard may wear it");
    }

    [Fact]
    public void The_allowed_list_of_a_class_holds_only_the_hennas_that_name_it()
    {
        var allowed = Datapack.Value.AllowedFor(11);

        allowed.Should().NotBeEmpty();
        allowed.Should().OnlyContain(henna => henna.IsAllowedFor(11));
        Datapack.Value.AllowedFor(999).Should().BeEmpty("a class the file does not name may wear none");
    }
}
