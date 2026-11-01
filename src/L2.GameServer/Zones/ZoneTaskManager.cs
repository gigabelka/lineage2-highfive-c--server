#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/DamageZone.java and EffectZone.java (their periodic tasks, which the reference schedules one for each zone that has characters inside) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using L2.Commons.Scheduling;
using L2.GameServer.Time;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Zones;

/// <summary>
/// Runs the periodic work of the zones, once per game tick. The reference schedules a task for each zone that has characters inside it; the port has one
/// task that runs every zone which asked for it. A zone leaves the task when its work stops, and asks again when a character enters it.
/// </summary>
/// <remarks>
/// A zone asks through a queue, which any thread may fill, and only the task's own thread changes the set of zones it runs. A zone that asks while the task
/// is running is run from the next tick, so no request is lost.
/// </remarks>
public sealed class ZoneTaskManager(IScheduler scheduler, GameTimeTaskManager clock, ILogger<ZoneTaskManager> logger) : IDisposable
{
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick);
    private readonly ConcurrentQueue<ZoneType> _pending = new();
    private readonly HashSet<ZoneType> _zones = [];
    private IScheduledTask? _task;

    /// <summary>The number of zones the task runs. It is read by the task's own thread, or by a test when the task is not started.</summary>
    internal int ActiveCount => _zones.Count;

    /// <summary>Starts the task at the game tick.</summary>
    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    /// <summary>Stops the task.</summary>
    public void Stop() => _task?.Cancel();

    /// <summary>Stops the task.</summary>
    public void Dispose() => Stop();

    /// <summary>Asks the task to run a zone's work. Any thread may ask; the zone is added when the task next runs.</summary>
    internal void Activate(ZoneType zone) => _pending.Enqueue(zone);

    /// <summary>
    /// Runs the work of every zone once at the current game tick. A zone that fails is logged and left in place, so the others go on. A zone whose work
    /// has stopped is taken off the task.
    /// </summary>
    internal void Tick()
    {
        while (_pending.TryDequeue(out var pending))
        {
            _zones.Add(pending);
        }

        var now = clock.GameTicks;
        foreach (var zone in _zones.ToArray())
        {
            try
            {
                if (!zone.RunTimer(now))
                {
                    _zones.Remove(zone);
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The periodic work of zone {ZoneId} failed at game tick {Tick}; the other zones go on.", zone.Id, now);
            }
        }
    }
}
