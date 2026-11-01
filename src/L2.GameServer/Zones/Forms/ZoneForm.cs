#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/ZoneForm.java (the shape of a zone: the test of a point, and the height range) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Zones;

/// <summary>
/// The shape of a zone in the plane, and its height range. A point is inside when its plane test passes and its height lies between the two heights,
/// both included. The reference's distance and random-point helpers belong to the fishing, the territory and the spawn code, which are not ported.
/// </summary>
public abstract class ZoneForm
{
    /// <summary>The low height of the zone, included.</summary>
    public int LowZ { get; }

    /// <summary>The high height of the zone, included.</summary>
    public int HighZ { get; }

    protected ZoneForm(int lowZ, int highZ)
    {
        LowZ = lowZ;
        HighZ = highZ;
    }

    /// <summary>Whether the point is inside the zone: its plane test and its height range.</summary>
    public bool IsInside(int x, int y, int z) => z >= LowZ && z <= HighZ && IsInsidePlane(x, y);

    /// <summary>
    /// The smallest rectangle that holds the shape, as inclusive bounds. The region index uses it to find the zones that a point can be in, so it may be larger
    /// than the shape but never smaller.
    /// </summary>
    public abstract Bounds Box { get; }

    /// <summary>Whether the point is inside the shape, ignoring the heights.</summary>
    protected abstract bool IsInsidePlane(int x, int y);
}

/// <summary>The inclusive bounds of a zone's shape, in the plane.</summary>
/// <param name="MinX">The least x.</param>
/// <param name="MinY">The least y.</param>
/// <param name="MaxX">The greatest x.</param>
/// <param name="MaxY">The greatest y.</param>
public readonly record struct Bounds(int MinX, int MinY, int MaxX, int MaxY);
