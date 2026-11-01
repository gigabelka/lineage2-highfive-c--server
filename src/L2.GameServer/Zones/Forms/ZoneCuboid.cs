#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/form/ZoneCuboid.java (a rectangle in the plane between two heights) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Zones;

/// <summary>
/// A rectangle in the plane. As the reference's <c>java.awt.Rectangle</c>, its east and south edges are not part of it: a point on x2 or y2 is outside.
/// </summary>
public sealed class ZoneCuboid : ZoneForm
{
    private readonly int _minX;
    private readonly int _minY;
    private readonly int _maxX;
    private readonly int _maxY;

    public ZoneCuboid(int x1, int x2, int y1, int y2, int z1, int z2)
        : base(Math.Min(z1, z2), Math.Max(z1, z2))
    {
        _minX = Math.Min(x1, x2);
        _maxX = Math.Max(x1, x2);
        _minY = Math.Min(y1, y2);
        _maxY = Math.Max(y1, y2);
    }

    public override Bounds Box => new(_minX, _minY, _maxX, _maxY);

    protected override bool IsInsidePlane(int x, int y) => x >= _minX && x < _maxX && y >= _minY && y < _maxY;
}
