#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/World.java (the grid constants and the region index) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.World;

/// <summary>
/// The coordinate system of the map. The map is a grid of 32768-unit tiles, and every tile is cut into 2048 × 2048 regions
/// horizontally. Vertically the world is cut into slices of 2000 units, so a region is a column position plus a slice index.
/// </summary>
public static class WorldGeometry
{
    /// <summary>Units per map tile.</summary>
    public const int TileSize = 32768;

    /// <summary>Bit shift from a coordinate to its region index: 2048 units per region.</summary>
    public const int ShiftBy = 11;

    public const int TileXMin = 11;
    public const int TileYMin = 10;
    public const int TileXMax = 26;
    public const int TileYMax = 26;
    public const int TileZeroCoordX = 20;
    public const int TileZeroCoordY = 18;

    /// <summary>Smallest and one-past-largest coordinate of the map on each horizontal axis.</summary>
    public const int WorldXMin = (TileXMin - TileZeroCoordX) * TileSize;
    public const int WorldYMin = (TileYMin - TileZeroCoordY) * TileSize;
    public const int WorldXMax = ((TileXMax - TileZeroCoordX) + 1) * TileSize;
    public const int WorldYMax = ((TileYMax - TileZeroCoordY) + 1) * TileSize;

    public const int WorldZMin = -16000;
    public const int WorldZMax = 16000;

    /// <summary>Height of one vertical slice.</summary>
    public const int ZRegionSize = 2000;

    /// <summary>Added to a shifted coordinate so that the smallest map coordinate maps to region index 0.</summary>
    public const int OffsetX = -(WorldXMin >> ShiftBy);
    public const int OffsetY = -(WorldYMin >> ShiftBy);

    /// <summary>Number of regions on each axis. The reference allocates one more on the horizontal axes; no coordinate reaches it.</summary>
    public const int RegionsX = (WorldXMax >> ShiftBy) + OffsetX;
    public const int RegionsY = (WorldYMax >> ShiftBy) + OffsetY;
    public const int RegionsZ = (WorldZMax - WorldZMin) / ZRegionSize;

    /// <summary>The horizontal region index of a coordinate, or -1 on the axis when it lies outside the map.</summary>
    public static int RegionIndexX(int x) => IsInsideX(x) ? (x >> ShiftBy) + OffsetX : -1;

    /// <summary>The horizontal region index of a coordinate, or -1 on the axis when it lies outside the map.</summary>
    public static int RegionIndexY(int y) => IsInsideY(y) ? (y >> ShiftBy) + OffsetY : -1;

    /// <summary>The vertical slice of a height. Heights outside the range go to the lowest or highest slice.</summary>
    public static int RegionIndexZ(int z)
    {
        if (z < WorldZMin)
        {
            return 0;
        }

        return Math.Min((z - WorldZMin) / ZRegionSize, RegionsZ - 1);
    }

    public static bool IsInsideX(int x) => x >= WorldXMin && x < WorldXMax;

    public static bool IsInsideY(int y) => y >= WorldYMin && y < WorldYMax;

    /// <summary>
    /// Moves a spawn point that lies beyond the map edge back inside it, by 5000 units from the edge, as the reference does before it
    /// places an object. Coordinates inside the map are returned unchanged.
    /// </summary>
    public static int ClampSpawnX(int x)
    {
        if (x > WorldXMax)
        {
            return WorldXMax - 5000;
        }

        return x < WorldXMin ? WorldXMin + 5000 : x;
    }

    /// <inheritdoc cref="ClampSpawnX"/>
    public static int ClampSpawnY(int y)
    {
        if (y > WorldYMax)
        {
            return WorldYMax - 5000;
        }

        return y < WorldYMin ? WorldYMin + 5000 : y;
    }
}
