#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/World.java (the region grid and the 3 × 3 × 3 neighbourhood) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;

namespace L2.GameServer.World;

/// <summary>
/// The region grid of the map. The reference builds all 1.1 million regions at start-up. Here a region is created the first time
/// something needs it: a region that nothing has entered costs nothing, and the grid answers the same questions either way.
/// </summary>
public sealed class WorldRegionGrid
{
    private readonly object _gate = new();
    private readonly WorldRegion?[,,] _regions = new WorldRegion?[WorldGeometry.RegionsX, WorldGeometry.RegionsY, WorldGeometry.RegionsZ];

    public WorldRegionGrid(IScheduler scheduler, WorldConfig config)
    {
        Scheduler = scheduler;
        Config = config;
    }

    public IScheduler Scheduler { get; }

    public WorldConfig Config { get; }

    /// <summary>The region that contains a point, or null when the point lies outside the map horizontally.</summary>
    public WorldRegion? Find(int x, int y, int z)
    {
        var indexX = WorldGeometry.RegionIndexX(x);
        var indexY = WorldGeometry.RegionIndexY(y);
        if (indexX < 0 || indexY < 0)
        {
            return null;
        }

        return Get(indexX, indexY, WorldGeometry.RegionIndexZ(z));
    }

    internal WorldRegion Get(int indexX, int indexY, int indexZ)
    {
        lock (_gate)
        {
            return _regions[indexX, indexY, indexZ] ??= new WorldRegion(this, indexX, indexY, indexZ);
        }
    }

    /// <summary>The 3 × 3 × 3 block around a region, clipped to the grid, with the region itself first.</summary>
    internal WorldRegion[] CreateSurrounding(WorldRegion center)
    {
        var surrounding = new List<WorldRegion>(27) { center };
        for (var x = Math.Max(0, center.IndexX - 1); x <= Math.Min(WorldGeometry.RegionsX - 1, center.IndexX + 1); x++)
        {
            for (var y = Math.Max(0, center.IndexY - 1); y <= Math.Min(WorldGeometry.RegionsY - 1, center.IndexY + 1); y++)
            {
                for (var z = Math.Max(0, center.IndexZ - 1); z <= Math.Min(WorldGeometry.RegionsZ - 1, center.IndexZ + 1); z++)
                {
                    if (x != center.IndexX || y != center.IndexY || z != center.IndexZ)
                    {
                        surrounding.Add(Get(x, y, z));
                    }
                }
            }
        }

        return [.. surrounding];
    }
}
