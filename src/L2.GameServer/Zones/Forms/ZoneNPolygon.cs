#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/form/ZoneNPoly.java (a polygon in the plane between two heights; the point test is the one of java.awt.Polygon.contains) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Zones;

/// <summary>
/// A polygon in the plane between two heights. The test of a point is the crossing count of <c>java.awt.Polygon.contains</c>, which the reference uses, so a
/// point on an edge is inside or outside as the reference decides it. A polygon with fewer than three corners holds nothing.
/// </summary>
public sealed class ZoneNPolygon : ZoneForm
{
    private readonly int[] _xs;
    private readonly int[] _ys;
    private readonly Bounds _box;

    /// <param name="xs">The x of each corner, in order.</param>
    /// <param name="ys">The y of each corner, in order.</param>
    public ZoneNPolygon(int[] xs, int[] ys, int z1, int z2)
        : base(Math.Min(z1, z2), Math.Max(z1, z2))
    {
        _xs = xs;
        _ys = ys;
        _box = new Bounds(xs.Min(), ys.Min(), xs.Max(), ys.Max());
    }

    public override Bounds Box => _box;

    protected override bool IsInsidePlane(int x, int y)
    {
        // The reference's bounding box is half-open, as java.awt.Rectangle is.
        if (_xs.Length <= 2 || x < _box.MinX || x >= _box.MaxX || y < _box.MinY || y >= _box.MaxY)
        {
            return false;
        }

        var hits = 0;
        var lastX = _xs[^1];
        var lastY = _ys[^1];
        for (var i = 0; i < _xs.Length; lastX = _xs[i], lastY = _ys[i], i++)
        {
            var curX = _xs[i];
            var curY = _ys[i];
            if (curY == lastY)
            {
                continue;
            }

            int leftX;
            if (curX < lastX)
            {
                if (x >= lastX)
                {
                    continue;
                }

                leftX = curX;
            }
            else
            {
                if (x >= curX)
                {
                    continue;
                }

                leftX = lastX;
            }

            double test1;
            double test2;
            if (curY < lastY)
            {
                if (y < curY || y >= lastY)
                {
                    continue;
                }

                if (x < leftX)
                {
                    hits++;
                    continue;
                }

                test1 = x - curX;
                test2 = y - curY;
            }
            else
            {
                if (y < lastY || y >= curY)
                {
                    continue;
                }

                if (x < leftX)
                {
                    hits++;
                    continue;
                }

                test1 = x - lastX;
                test2 = y - lastY;
            }

            if (test1 < test2 / (lastY - curY) * (lastX - curX))
            {
                hits++;
            }
        }

        return (hits & 1) != 0;
    }
}
