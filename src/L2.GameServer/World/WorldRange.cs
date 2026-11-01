#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/LocationUtil.java (checkIfInRange, with the height of the objects counted) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.World;

/// <summary>The range checks between two objects, as the reference's location utilities make them.</summary>
public static class WorldRange
{
    /// <summary>
    /// True when <paramref name="other"/> is within <paramref name="range"/> of <paramref name="origin"/>. The distance is measured in three
    /// dimensions between the two positions, and the collision radius of each creature is added to the range. Objects in different instances are
    /// never in range of each other.
    /// </summary>
    public static bool IsInRange(int range, WorldObject origin, WorldObject other)
    {
        if (origin.InstanceId != other.InstanceId)
        {
            return false;
        }

        var combinedRadius = RadiusOf(origin) + RadiusOf(other);
        return origin.CalculateDistance3D(other) <= range + combinedRadius;
    }

    private static double RadiusOf(WorldObject obj) => obj is Creature creature ? creature.CollisionRadius : 0;
}
