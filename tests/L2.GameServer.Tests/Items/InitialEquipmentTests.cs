using FluentAssertions;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Items;

public sealed class InitialEquipmentTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("l2-equipment-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void A_class_gives_its_items_in_the_file_order_with_their_counts_and_worn_flags()
    {
        var equipment = Load("""
            <list>
              <equipment classId="0">
                <item id="2369" count="1" equipped="true" />
                <item id="10" count="1" />
                <item id="10650" count="5" />
              </equipment>
            </list>
            """);

        equipment.For(0).Should().Equal(
            new InitialItem(2369, 1, Equipped: true),
            new InitialItem(10, 1, Equipped: false),
            new InitialItem(10650, 5, Equipped: false));
    }

    [Fact]
    public void A_class_with_no_entry_starts_with_no_items()
    {
        var equipment = Load("""<list><equipment classId="0"><item id="10" /></equipment></list>""");

        equipment.For(31).Should().BeEmpty();
    }

    [Fact]
    public void A_count_below_one_is_refused()
    {
        var act = () => Load("""<list><equipment classId="0"><item id="10" count="0" /></equipment></list>""");

        act.Should().Throw<InvalidDataException>().WithMessage("*count*");
    }

    [Fact]
    public void A_class_with_two_entries_is_refused()
    {
        var act = () => Load("""
            <list>
              <equipment classId="0"><item id="10" /></equipment>
              <equipment classId="0"><item id="11" /></equipment>
            </list>
            """);

        act.Should().Throw<InvalidDataException>().WithMessage("*class 0*");
    }

    private InitialEquipment Load(string xml)
    {
        var path = Path.Combine(_directory, "initialEquipment.xml");
        File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + xml);
        return InitialEquipment.Load(path);
    }
}
