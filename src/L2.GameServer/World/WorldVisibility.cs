#nullable enable
using L2.GameServer.Actors;

namespace L2.GameServer.World;

/// <summary>
/// What a character sees, and the notices that tell it when that changes. An object is seen by what stands in the 27 regions around it, in its
/// instance. When an object appears, leaves or changes region, the characters on both sides of the change are told, as the reference's region switch
/// tells them. A walk and its stop go to the characters that see the walker, and to the walker itself.
/// </summary>
internal static class WorldVisibility
{
    /// <summary>
    /// Every spawned object that shares the instance of <paramref name="obj"/> and stands in the 27 regions around it, except the object itself. Empty
    /// while the object is not spawned.
    /// </summary>
    internal static HashSet<WorldObject> VisibleFrom(WorldObject obj)
    {
        var visible = new HashSet<WorldObject>();
        if (!obj.IsSpawned || obj.Region is null)
        {
            return visible;
        }

        foreach (var region in obj.Region.Surrounding)
        {
            foreach (var other in region.Snapshot())
            {
                if (!ReferenceEquals(other, obj) && other.IsSpawned && other.InstanceId == obj.InstanceId)
                {
                    visible.Add(other);
                }
            }
        }

        return visible;
    }

    /// <summary>Tells the characters on both sides of a change that <paramref name="obj"/> has come into view of some objects and gone out of view of others.</summary>
    internal static void ExchangeVisibility(WorldObject obj, ISet<WorldObject> before, ISet<WorldObject> after)
    {
        foreach (var other in before)
        {
            if (!after.Contains(other))
            {
                Forget(obj, other);
            }
        }

        foreach (var other in after)
        {
            if (!before.Contains(other))
            {
                See(obj, other);
            }
        }
    }

    /// <summary>The object has appeared in the world: the characters around it are shown it, and it is shown them.</summary>
    internal static void ShowToNearby(WorldObject obj)
    {
        foreach (var other in VisibleFrom(obj))
        {
            See(obj, other);
        }
    }

    /// <summary>The object leaves the world: the characters around it stop showing it. The object's own client is not told, because it leaves as well.</summary>
    internal static void HideFromNearby(WorldObject obj)
    {
        foreach (var other in VisibleFrom(obj))
        {
            if (other is Player watcher)
            {
                watcher.Notifier?.ForgetObject(obj);
            }
        }
    }

    /// <summary>
    /// Tells a creature's own client, when it is a character, and the characters that see it that it walks to a point, as the reference's broadcast of
    /// <c>MoveToLocation</c> does. The reference's broadcast reaches the walker too, so a walk the server starts for a character is shown to its client.
    /// </summary>
    internal static void BroadcastMove(Creature creature, int destinationX, int destinationY, int destinationZ)
    {
        if (creature is Player self)
        {
            self.Notifier?.SeeMove(creature, destinationX, destinationY, destinationZ);
        }

        foreach (var other in VisibleFrom(creature))
        {
            if (other is Player watcher)
            {
                watcher.Notifier?.SeeMove(creature, destinationX, destinationY, destinationZ);
            }
        }
    }

    /// <summary>
    /// Tells a creature's own client, when it is a character, and the characters that see it that it has stopped where it stands, as the reference's
    /// broadcast of <c>StopMove</c> does.
    /// </summary>
    internal static void BroadcastStop(Creature creature)
    {
        if (creature is Player self)
        {
            self.Notifier?.SeeStop(creature);
        }

        foreach (var other in VisibleFrom(creature))
        {
            if (other is Player watcher)
            {
                watcher.Notifier?.SeeStop(creature);
            }
        }
    }

    /// <summary>
    /// Tells a creature's own client, when it is a character, and the characters that see it that it has swung at a target, as the reference's broadcast of
    /// <c>Attack</c> does. The reference's broadcast reaches the attacker too.
    /// </summary>
    internal static void BroadcastAttack(Creature attacker, Creature target, int damage, int flags)
    {
        if (attacker is Player self)
        {
            self.Notifier?.SeeAttack(attacker, target, damage, flags);
        }

        foreach (var other in VisibleFrom(attacker))
        {
            if (other is Player watcher)
            {
                watcher.Notifier?.SeeAttack(attacker, target, damage, flags);
            }
        }
    }

    /// <summary>
    /// Tells a creature's own client, when it is a character, and the characters that see it that it has started its automatic attack, as the reference's
    /// broadcast of <c>AutoAttackStart</c> does.
    /// </summary>
    internal static void BroadcastAutoAttackStart(Creature creature)
    {
        if (creature is Player self)
        {
            self.Notifier?.SeeAutoAttackStart(creature);
        }

        foreach (var other in VisibleFrom(creature))
        {
            if (other is Player watcher)
            {
                watcher.Notifier?.SeeAutoAttackStart(creature);
            }
        }
    }

    /// <summary>
    /// Tells a creature's own client, when it is a character, and the characters that see it that it has stopped its automatic attack, as the reference's
    /// broadcast of <c>AutoAttackStop</c> does.
    /// </summary>
    internal static void BroadcastAutoAttackStop(Creature creature)
    {
        if (creature is Player self)
        {
            self.Notifier?.SeeAutoAttackStop(creature);
        }

        foreach (var other in VisibleFrom(creature))
        {
            if (other is Player watcher)
            {
                watcher.Notifier?.SeeAutoAttackStop(creature);
            }
        }
    }

    /// <summary>Tells the characters that see a character that it has selected an object, as the reference's <c>TargetSelected</c> broadcast does. The selector is not told.</summary>
    internal static void BroadcastTargetSelected(Player selector, WorldObject target)
    {
        foreach (var other in VisibleFrom(selector))
        {
            if (other is Player watcher)
            {
                watcher.Notifier?.SeeTargetSelected(selector, target);
            }
        }
    }

    /// <summary>
    /// Tells a creature that it has no target any more, and the characters that see it, as the reference's <c>TargetUnselected</c> broadcast does. The
    /// reference's broadcast reaches the creature's own client too.
    /// </summary>
    internal static void BroadcastTargetUnselected(Creature who)
    {
        if (who is Player self)
        {
            self.Notifier?.SeeTargetUnselected(who);
        }

        foreach (var other in VisibleFrom(who))
        {
            if (other is Player watcher)
            {
                watcher.Notifier?.SeeTargetUnselected(who);
            }
        }
    }

    /// <summary>Shows <paramref name="other"/> to <paramref name="obj"/> and <paramref name="obj"/> to <paramref name="other"/>, where each one is a character.</summary>
    private static void See(WorldObject obj, WorldObject other)
    {
        if (other is Player watcher)
        {
            watcher.Notifier?.SeeObject(obj);
        }

        if (obj is Player self)
        {
            self.Notifier?.SeeObject(other);
        }
    }

    /// <summary>Removes <paramref name="other"/> from the view of <paramref name="obj"/> and the reverse, where each one is a character.</summary>
    private static void Forget(WorldObject obj, WorldObject other)
    {
        if (other is Player watcher)
        {
            watcher.Notifier?.ForgetObject(obj);
        }

        if (obj is Player self)
        {
            self.Notifier?.ForgetObject(other);
        }
    }
}
