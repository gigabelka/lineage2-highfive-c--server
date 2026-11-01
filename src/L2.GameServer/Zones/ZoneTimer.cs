#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/DamageZone.java and EffectZone.java (the first run after the initial delay, then every reuse, both in milliseconds) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Time;

namespace L2.GameServer.Zones;

/// <summary>
/// The schedule of a zone's periodic work, in game ticks: the first run comes after the initial delay, and the runs repeat at the reuse. The reference's
/// delays are in milliseconds, and they are rounded down to whole ticks of 100 ms, as the port's other timers round them. The delays are set from the data
/// after the zone is made, so they are read when the schedule starts.
/// </summary>
internal sealed class ZoneTimer(int initialDelayMilliseconds, int reuseMilliseconds)
{
    private int _nextTick;

    /// <summary>The delay before the first run, in milliseconds.</summary>
    public int InitialDelayMilliseconds { get; set; } = initialDelayMilliseconds;

    /// <summary>The delay between two runs, in milliseconds.</summary>
    public int ReuseMilliseconds { get; set; } = reuseMilliseconds;

    /// <summary>Whether the zone's work is scheduled and not yet stopped.</summary>
    public bool Running { get; private set; }

    /// <summary>
    /// Schedules the work from the tick, when it is not scheduled already. Returns true when the caller must hand the zone to the task manager, which runs
    /// it from then on.
    /// </summary>
    public bool Start(int tick)
    {
        if (Running)
        {
            return false;
        }

        Running = true;
        _nextTick = tick + InitialDelayMilliseconds / GameTimeTaskManager.MillisInTick;
        return true;
    }

    /// <summary>Whether the work is due at the tick. When it is, the next run is set one reuse later.</summary>
    public bool TakeDue(int tick)
    {
        if (tick < _nextTick)
        {
            return false;
        }

        _nextTick = tick + ReuseMilliseconds / GameTimeTaskManager.MillisInTick;
        return true;
    }

    /// <summary>Stops the schedule. A later <see cref="Start"/> schedules it again.</summary>
    public void Stop() => Running = false;
}
