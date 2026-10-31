#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/enums/creature/Position.java (where one creature stands relative to another, from the headings) and util/LocationUtil.java (the heading and the angle between two points) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.World;

namespace L2.GameServer.Stats;

/// <summary>Where an attacker stands relative to its target. A back attack is worth more than a front one, and a side attack is between them.</summary>
public enum AttackPosition
{
    Side,
    Front,
    Back,
}

/// <summary>The geometry the combat formulas read: the heading between two points, the position of one object against another, and Java's rounding.</summary>
public static class Geometry
{
    /// <summary>Java's <c>Math.toDegrees</c> constant, so an angle is the reference's to the last digit.</summary>
    private const double DegreesPerRadian = 57.29577951308232;

    /// <summary>The client's heading of the direction from one point to another. The units are 65536 to a turn.</summary>
    public static int HeadingFrom(int originX, int originY, int targetX, int targetY)
    {
        var angle = AngleFrom(originX, originY, targetX, targetY);
        return (int)(angle * 182.044444444);
    }

    /// <summary>The direction from one point to another, in degrees from 0 to 360, as the reference's <c>calculateAngleFrom</c> gives it.</summary>
    public static double AngleFrom(int originX, int originY, int targetX, int targetY)
    {
        var angle = Math.Atan2(targetY - originY, targetX - originX) * DegreesPerRadian;
        return angle < 0 ? angle + 360 : angle;
    }

    /// <summary>
    /// The position of <paramref name="from"/> against <paramref name="to"/>, from the difference between the target's heading and the direction to the
    /// attacker. The bands are the reference's, and the unsigned comparisons of its code are kept as they are.
    /// </summary>
    public static AttackPosition PositionOf(WorldObject from, WorldObject to)
    {
        var heading = Math.Abs(to.Heading - HeadingFrom(from.X, from.Y, to.X, to.Y));
        if ((heading >= 0x2000 && heading <= 0x6000) || (uint)(heading - 0xA000) <= 0x4000)
        {
            return AttackPosition.Side;
        }

        return (uint)(heading - 0x2000) <= 0xC000 ? AttackPosition.Front : AttackPosition.Back;
    }

    /// <summary>Java's <c>Math.round</c>: the nearest whole number, with a half rounded up. C#'s default rounds a half to the even number.</summary>
    public static double JavaRound(double value) => Math.Floor(value + 0.5);
}
