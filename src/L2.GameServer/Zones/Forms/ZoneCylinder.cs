#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/form/ZoneCylinder.java (a circle in the plane between two heights) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Zones;

/// <summary>A circle in the plane, the edge included, between two heights. The heights are kept in the order the data gives them, as the reference keeps them.</summary>
public sealed class ZoneCylinder : ZoneForm
{
    private readonly int _x;
    private readonly int _y;
    private readonly int _radius;
    private readonly long _squaredRadius;

    public ZoneCylinder(int x, int y, int z1, int z2, int radius)
        : base(z1, z2)
    {
        _x = x;
        _y = y;
        _radius = radius;
        _squaredRadius = (long)radius * radius;
    }

    public override Bounds Box => new(_x - _radius, _y - _radius, _x + _radius, _y + _radius);

    protected override bool IsInsidePlane(int x, int y)
    {
        var dx = (long)_x - x;
        var dy = (long)_y - y;
        return (dx * dx) + (dy * dy) <= _squaredRadius;
    }
}
