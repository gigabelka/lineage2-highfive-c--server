using FluentAssertions;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.World;

public sealed class WorldRegionGridTests
{
    [Fact]
    public void A_region_in_the_middle_of_the_map_has_27_regions_around_it_with_itself_first()
    {
        var fixture = WorldFixture.Create();
        var center = fixture.Registry.Grid.Find(82512, 148649, -3495)!;

        var surrounding = center.Surrounding;

        surrounding.Should().HaveCount(27);
        surrounding[0].Should().BeSameAs(center);
        surrounding.Should().OnlyHaveUniqueItems();
        surrounding.Should().OnlyContain(region =>
            Math.Abs(region.IndexX - center.IndexX) <= 1
            && Math.Abs(region.IndexY - center.IndexY) <= 1
            && Math.Abs(region.IndexZ - center.IndexZ) <= 1);
    }

    [Fact]
    public void The_neighbourhood_is_three_dimensional_so_the_slices_above_and_below_are_included()
    {
        var fixture = WorldFixture.Create();
        var center = fixture.Registry.Grid.Find(82512, 148649, -3495)!;

        center.Surrounding.Should().Contain(region => region.IndexZ == center.IndexZ + 1);
        center.Surrounding.Should().Contain(region => region.IndexZ == center.IndexZ - 1);
    }

    [Fact]
    public void A_corner_region_has_only_the_regions_that_exist_around_it()
    {
        var fixture = WorldFixture.Create();
        var corner = fixture.Registry.Grid.Get(0, 0, 0);

        corner.Surrounding.Should().HaveCount(8, "the grid ends at the first region on each axis, so only 2 × 2 × 2 remain");
    }

    [Fact]
    public void The_same_point_gives_the_same_region_object()
    {
        var fixture = WorldFixture.Create();

        var first = fixture.Registry.Grid.Find(82512, 148649, -3495);
        var second = fixture.Registry.Grid.Find(82000, 148000, -3400);

        first.Should().NotBeNull();
        second.Should().BeSameAs(first, "both points fall in the same 2048 × 2048 × 2000 cell");
    }

    [Fact]
    public void A_point_outside_the_map_has_no_region()
    {
        var fixture = WorldFixture.Create();

        fixture.Registry.Grid.Find(WorldGeometry.WorldXMax, 0, 0).Should().BeNull();
    }
}
