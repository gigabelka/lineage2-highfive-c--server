using FluentAssertions;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.World;

public sealed class WorldGeometryTests
{
    [Fact]
    public void The_grid_has_the_reference_dimensions()
    {
        WorldGeometry.RegionsX.Should().Be(256);
        WorldGeometry.RegionsY.Should().Be(272);
        WorldGeometry.RegionsZ.Should().Be(16);
        WorldGeometry.OffsetX.Should().Be(144);
        WorldGeometry.OffsetY.Should().Be(128);
    }

    [Fact]
    public void The_sandbox_and_trainer_coordinates_map_to_their_regions()
    {
        // The Giran sandbox point and the Timak Outpost default of the trainer.
        WorldGeometry.RegionIndexX(82512).Should().Be(184);
        WorldGeometry.RegionIndexY(148649).Should().Be(200);
        WorldGeometry.RegionIndexZ(-3495).Should().Be(6);

        WorldGeometry.RegionIndexX(72300).Should().Be(179);
        WorldGeometry.RegionIndexY(81100).Should().Be(167);
        WorldGeometry.RegionIndexZ(-3474).Should().Be(6);
    }

    [Fact]
    public void Points_outside_the_map_have_no_horizontal_region()
    {
        WorldGeometry.RegionIndexX(WorldGeometry.WorldXMax).Should().Be(-1);
        WorldGeometry.RegionIndexY(WorldGeometry.WorldYMin - 1).Should().Be(-1);
    }

    [Fact]
    public void Heights_beyond_the_range_go_to_the_lowest_or_highest_slice()
    {
        WorldGeometry.RegionIndexZ(-20000).Should().Be(0);
        WorldGeometry.RegionIndexZ(20000).Should().Be(WorldGeometry.RegionsZ - 1);
    }

    [Fact]
    public void A_spawn_point_beyond_the_edge_is_moved_5000_units_inside_it()
    {
        WorldGeometry.ClampSpawnX(WorldGeometry.WorldXMax + 1).Should().Be(WorldGeometry.WorldXMax - 5000);
        WorldGeometry.ClampSpawnX(WorldGeometry.WorldXMin - 1).Should().Be(WorldGeometry.WorldXMin + 5000);
        WorldGeometry.ClampSpawnY(WorldGeometry.WorldYMax + 1).Should().Be(WorldGeometry.WorldYMax - 5000);
        WorldGeometry.ClampSpawnY(WorldGeometry.WorldYMin - 1).Should().Be(WorldGeometry.WorldYMin + 5000);
    }

    [Fact]
    public void A_spawn_point_inside_the_map_is_not_moved()
    {
        WorldGeometry.ClampSpawnX(82512).Should().Be(82512);
        WorldGeometry.ClampSpawnY(148649).Should().Be(148649);
    }
}
