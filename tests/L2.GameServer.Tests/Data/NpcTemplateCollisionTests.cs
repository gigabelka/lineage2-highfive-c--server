using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Data;
using Xunit;

namespace L2.GameServer.Tests.Data;

public sealed class NpcTemplateCollisionTests
{
    [Fact]
    public void The_collision_radius_and_height_are_read_from_the_collision_element()
    {
        var source = XElement.Parse("""<npc id="20583"><collision><radius normal="8" /><height normal="5.5" /></collision></npc>""");

        var template = new NpcTemplate(20583, "Test", "Monster", 40, source);

        template.CollisionRadius.Should().Be(8);
        template.CollisionHeight.Should().Be(5.5);
    }

    [Fact]
    public void A_template_with_no_collision_element_has_no_radius_and_no_height()
    {
        var template = new NpcTemplate(1, "Test", "Monster", 1, XElement.Parse("""<npc id="1" />"""));

        template.CollisionRadius.Should().Be(0);
        template.CollisionHeight.Should().Be(0);
    }
}
