using FluentAssertions;
using L2.GameServer.Zones;
using Xunit;

namespace L2.GameServer.Tests.Zones;

/// <summary>
/// The shapes of a zone. The cuboid's east and south edges are outside, as <c>java.awt.Rectangle</c> has them; the cylinder's edge is inside; the polygon's test
/// is the crossing count of <c>java.awt.Polygon</c>; and every shape is bounded by its height range, both heights included.
/// </summary>
public sealed class ZoneFormTests
{
    [Fact]
    public void A_cuboid_includes_its_west_and_north_edges_and_excludes_its_east_and_south_edges()
    {
        var form = new ZoneCuboid(0, 100, 0, 50, -10, 10);

        form.IsInside(0, 0, 0).Should().BeTrue("the north-west corner is part of the zone");
        form.IsInside(99, 49, 0).Should().BeTrue();
        form.IsInside(100, 10, 0).Should().BeFalse("the east edge belongs to the next region, as java.awt.Rectangle reads it");
        form.IsInside(10, 50, 0).Should().BeFalse("the south edge is outside too");
    }

    [Fact]
    public void A_cuboid_takes_its_corners_in_either_order()
    {
        var form = new ZoneCuboid(100, 0, 50, 0, 10, -10);

        form.IsInside(50, 25, 0).Should().BeTrue();
        form.LowZ.Should().Be(-10);
        form.HighZ.Should().Be(10);
    }

    [Fact]
    public void A_cylinder_includes_its_edge_and_excludes_the_point_beyond_it()
    {
        var form = new ZoneCylinder(1000, 1000, -50, 50, 100);

        form.IsInside(1000, 1000, 0).Should().BeTrue("the centre is inside");
        form.IsInside(1100, 1000, 0).Should().BeTrue("a point at exactly the radius is inside");
        form.IsInside(1070, 1070, 0).Should().BeTrue("the diagonal point at 99 units is inside: 70 squared twice is 9800");
        form.IsInside(1071, 1071, 0).Should().BeFalse("the diagonal point at 100.4 units is outside: 71 squared twice is 10082");
        form.IsInside(1101, 1000, 0).Should().BeFalse("one unit beyond the radius is outside");
    }

    [Fact]
    public void A_polygon_is_inside_when_its_crossing_count_is_odd()
    {
        var square = new ZoneNPolygon([0, 100, 100, 0], [0, 0, 100, 100], -10, 10);

        square.IsInside(50, 50, 0).Should().BeTrue();
        square.IsInside(150, 50, 0).Should().BeFalse();
        square.IsInside(-1, 50, 0).Should().BeFalse();
    }

    [Fact]
    public void A_polygon_excludes_its_east_edge_and_includes_its_west_edge()
    {
        var square = new ZoneNPolygon([0, 100, 100, 0], [0, 0, 100, 100], -10, 10);

        square.IsInside(0, 50, 0).Should().BeTrue("the west edge is inside, as the reference's crossing count gives it");
        square.IsInside(100, 50, 0).Should().BeFalse("the east edge is outside");
    }

    [Fact]
    public void A_concave_polygon_excludes_the_notch()
    {
        // An L-shape: the upper right quarter is cut away.
        var shape = new ZoneNPolygon([0, 100, 100, 50, 50, 0], [0, 0, 50, 50, 100, 100], -10, 10);

        shape.IsInside(25, 25, 0).Should().BeTrue("the lower part is inside");
        shape.IsInside(25, 75, 0).Should().BeTrue("the left arm is inside");
        shape.IsInside(75, 75, 0).Should().BeFalse("the notch is outside");
    }

    [Fact]
    public void A_polygon_with_fewer_than_three_corners_holds_nothing()
    {
        var line = new ZoneNPolygon([0, 100], [0, 100], -10, 10);

        line.IsInside(50, 50, 0).Should().BeFalse();
    }

    [Theory]
    [InlineData(-11)]
    [InlineData(11)]
    public void Every_shape_is_bounded_by_its_height_range(int z)
    {
        new ZoneCuboid(0, 100, 0, 100, -10, 10).IsInside(50, 50, z).Should().BeFalse();
        new ZoneCylinder(50, 50, -10, 10, 100).IsInside(50, 50, z).Should().BeFalse();
        new ZoneNPolygon([0, 100, 100, 0], [0, 0, 100, 100], -10, 10).IsInside(50, 50, z).Should().BeFalse();
    }

    [Theory]
    [InlineData(-10)]
    [InlineData(10)]
    public void The_height_range_includes_both_of_its_heights(int z)
    {
        new ZoneCuboid(0, 100, 0, 100, -10, 10).IsInside(50, 50, z).Should().BeTrue();
    }

    [Fact]
    public void The_bounds_of_a_shape_hold_every_point_that_is_inside_it()
    {
        var shapes = new ZoneForm[]
        {
            new ZoneCuboid(-300, 200, -100, 400, 0, 0),
            new ZoneCylinder(-50, 50, 0, 0, 120),
            new ZoneNPolygon([-200, 300, 0], [-100, 50, 400], 0, 0),
        };

        foreach (var shape in shapes)
        {
            var box = shape.Box;
            for (var x = box.MinX - 5; x <= box.MaxX + 5; x += 7)
            {
                for (var y = box.MinY - 5; y <= box.MaxY + 5; y += 7)
                {
                    if (shape.IsInside(x, y, 0))
                    {
                        x.Should().BeInRange(box.MinX, box.MaxX);
                        y.Should().BeInRange(box.MinY, box.MaxY);
                    }
                }
            }
        }
    }
}
