#nullable enable
// Ported from L2 J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Creature.java (the magic use task that lands a cast when its delay runs out) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using L2.Commons.Scheduling;
using L2.GameServer.Actors;
using L2.GameServer.Time;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Skills;

/// <summary>
/// Lands the casts that are due, once per game tick. The reference schedules one task for each cast; the port has one task, which lands the casts of the
/// creatures that asked for it. A creature leaves the task when its cast has landed or been broken, and asks again when it starts another cast.
/// </summary>
/// <remarks>
/// The creatures are asked to register through a queue, which any thread may fill, and only the task's own thread changes the set it runs. A creature that is
/// queued while the task is landing another stays queued and is run on the next tick, so no registration is lost.
/// </remarks>
public sealed class SkillCastTaskManager(IScheduler scheduler, GameTimeTaskManager clock, ILogger<SkillCastTaskManager> logger) : IDisposable
{
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick);
    private readonly ConcurrentQueue<Creature> _pending = new();
    private readonly HashSet<Creature> _casters = [];
    private IScheduledTask? _task;

    /// <summary>The number of creatures the task holds. It is read by the task's own thread, or by a test when the task is not started.</summary>
    internal int CasterCount => _casters.Count;

    /// <summary>Starts the task at the game tick.</summary>
    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    /// <summary>Stops the task.</summary>
    public void Stop() => _task?.Cancel();

    /// <summary>Stops the task.</summary>
    public void Dispose() => Stop();

    /// <summary>Asks the task to land the casts of a creature. Any thread may ask; the creature is added when the task next runs.</summary>
    internal void Enqueue(Creature caster) => _pending.Enqueue(caster);

    /// <summary>
    /// Lands the casts that are due at the current game tick. A cast that fails is logged and the creature is left out, so the others go on. A creature with no
    /// cast left is taken off the task.
    /// </summary>
    internal void Tick()
    {
        while (_pending.TryDequeue(out var pending))
        {
            _casters.Add(pending);
        }

        var now = clock.GameTicks;
        foreach (var caster in _casters.ToArray())
        {
            try
            {
                SkillCastFlow.Tick(caster);
                if (caster.Cast is null)
                {
                    _casters.Remove(caster);
                }
            }
            catch (Exception exception)
            {
                _casters.Remove(caster);
                logger.LogWarning(exception, "The cast of a creature failed at game tick {Tick}; the others go on.", now);
            }
        }
    }
}
