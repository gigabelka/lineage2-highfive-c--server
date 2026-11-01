using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Data;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Data;

/// <summary>
/// The death drop of a template: a group gives at most one of its items, by its chance, and an item outside a group drops by its own chance, with a count
/// between its two counts. The rolls of the tests are the ones that cannot fail: a certain group, an impossible group, and the bounds of a count.
/// </summary>
public sealed class NpcDropTableTests
{
    [Fact]
    public void A_group_of_one_hundred_percent_gives_its_item_every_time()
    {
        var table = NpcDropTable.From(NpcFixtures.Mob(20583, drops: [(57, 100)]));

        for (var roll = 0; roll < 20; roll++)
        {
            table.Roll().Should().ContainSingle(entry => entry.ItemId == 57 && entry.Count == 1);
        }
    }

    [Fact]
    public void A_group_of_no_chance_gives_nothing()
    {
        var table = NpcDropTable.From(NpcFixtures.Mob(20583, drops: [(57, 0)]));

        for (var roll = 0; roll < 20; roll++)
        {
            table.Roll().Should().BeEmpty();
        }
    }

    [Fact]
    public void A_group_gives_only_one_of_its_items_even_when_all_of_them_are_certain()
    {
        var table = NpcDropTable.From(WithDropList("""
            <dropLists>
              <drop>
                <group chance="100">
                  <item id="1" min="1" max="1" chance="50" />
                  <item id="2" min="1" max="1" chance="50" />
                </group>
              </drop>
            </dropLists>
            """));

        for (var roll = 0; roll < 20; roll++)
        {
            var drops = table.Roll();
            drops.Should().HaveCount(1, "a group gives at most one item");
            drops[0].ItemId.Should().BeOneOf(1, 2);
        }
    }

    [Fact]
    public void A_count_is_between_the_minimum_and_the_maximum_of_its_item()
    {
        var table = NpcDropTable.From(WithDropList("""
            <dropLists>
              <drop>
                <group chance="100">
                  <item id="57" min="3" max="5" chance="100" />
                </group>
              </drop>
            </dropLists>
            """));

        for (var roll = 0; roll < 50; roll++)
        {
            table.Roll().Single().Count.Should().BeInRange(3, 5);
        }
    }

    [Fact]
    public void A_template_with_no_drop_list_has_nothing_to_roll()
    {
        var table = NpcDropTable.From(NpcFixtures.Mob(20583));

        table.Roll().Should().BeEmpty();
    }

    /// <summary>A monster's template whose drop list is the given one, in place of the empty list the fixture writes.</summary>
    private static NpcTemplate WithDropList(string dropLists)
    {
        var template = NpcFixtures.Mob(20583);
        var source = new XElement(template.Source);
        source.Element("dropLists")!.ReplaceWith(XElement.Parse(dropLists));
        return new NpcTemplate(template.Id, template.Name, template.Type, template.Level, source);
    }
}
