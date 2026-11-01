#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/BuffFinishTask.java (the periodic check of the buffs' end times, which the reference runs as one task for each creature's buffs) and java/org/l2jmobius/gameserver/mechanics/skill/BuffInfo.java (the effect tick tasks) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using L2.Commons.Scheduling;
using L2.GameServer.Time;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Effects;

/// <summary>
/// Runs the effect lists that hold a timed buff, once per game tick. The reference schedules a task for each creature's buffs and one for each effect with
/// ticks; the port has one task, which runs every list that asked for it. A list leaves the task when it has no timed buff left, and asks again when it
/// gets one.
/// </summary>
/// <remarks>
/// The lists are asked to register through a queue, which any thread may fill, and only the task's own thread changes the set of lists it runs. A list that
/// is queued while the task is finishing it stays queued and is run on the next tick, so no registration is lost.
/// </remarks>
public sealed class EffectTaskManager(IScheduler scheduler, GameTimeTaskManager clock, ILogger<EffectTaskManager> logger) : IDisposable
{
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick);
    private readonly ConcurrentQueue<EffectList> _pending = new();
    private readonly HashSet<EffectList> _lists = [];
    private IScheduledTask? _task;

    /// <summary>The number of lists the task runs. It is read by the task's own thread, or by a test when the task is not started.</summary>
    internal int ListCount => _lists.Count;

    /// <summary>Starts the task at the game tick.</summary>
    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    /// <summary>Stops the task.</summary>
    public void Stop() => _task?.Cancel();

    /// <summary>Stops the task.</summary>
    public void Dispose() => Stop();

    /// <summary>Asks the task to run a list. Any thread may ask; the list is added when the task next runs.</summary>
    internal void Enqueue(EffectList list) => _pending.Enqueue(list);

    /// <summary>
    /// Runs every list once at the current game tick. A list that fails is logged and left in place, so the others go on. A list that has no timed buff
    /// left is taken off the task.
    /// </summary>
    internal void Tick()
    {
        while (_pending.TryDequeue(out var pending))
        {
            _lists.Add(pending);
        }

        var now = clock.GameTicks;
        foreach (var list in _lists.ToArray())
        {
            try
            {
                if (!list.Tick(now))
                {
                    _lists.Remove(list);
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The effects of a creature failed at game tick {Tick}; the others go on.", now);
            }
        }
    }
}
