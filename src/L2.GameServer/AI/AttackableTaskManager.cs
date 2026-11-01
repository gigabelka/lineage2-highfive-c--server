#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/taskmanagers/AttackableThinkTaskManager.java (the periodic thinking of the attackables, once a second) and DecayTaskManager.java (the removal of a corpse when its time has passed) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;
using L2.GameServer.Actors;
using L2.GameServer.Time;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.AI;

/// <summary>
/// Thinks for every attackable once a second, and removes the corpses whose time has passed. The reference runs one task for the thinking and one for the
/// decay, with a fixed pool of threads; the port has one task, which runs both on the same second. A monster joins the task when it spawns and leaves it when
/// it leaves the world.
/// </summary>
/// <remarks>
/// The corpses decay on the second's tick, not on their own tick, so a corpse may stay up to a second longer than its time, which the reference's decay task
/// also allows.
/// </remarks>
public sealed class AttackableTaskManager(IScheduler scheduler, GameTimeTaskManager clock, ILogger<AttackableTaskManager> logger) : IDisposable
{
    /// <summary>The period of the thinking: one second, as the reference's think task.</summary>
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(1000);

    private readonly object _gate = new();
    private readonly HashSet<Attackable> _attackables = [];
    private IScheduledTask? _task;

    /// <summary>The number of attackables the task runs.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _attackables.Count;
            }
        }
    }

    /// <summary>Starts the task, once a second.</summary>
    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    /// <summary>Stops the task.</summary>
    public void Stop() => _task?.Cancel();

    /// <summary>Stops the task.</summary>
    public void Dispose() => Stop();

    /// <summary>Adds a monster to the task, when it spawns.</summary>
    internal void Add(Attackable attackable)
    {
        lock (_gate)
        {
            _attackables.Add(attackable);
        }
    }

    /// <summary>Takes a monster off the task, when it leaves the world.</summary>
    internal void Remove(Attackable attackable)
    {
        lock (_gate)
        {
            _attackables.Remove(attackable);
        }
    }

    /// <summary>
    /// Runs once: each live monster thinks, and each corpse whose time has passed leaves the world. A monster that fails is logged, and the others go on.
    /// </summary>
    internal void Tick()
    {
        Attackable[] attackables;
        lock (_gate)
        {
            attackables = [.. _attackables];
        }

        var now = clock.GameTicks;
        foreach (var attackable in attackables)
        {
            try
            {
                if (attackable.IsDead)
                {
                    if (attackable.DecayTick is { } decayTick && now >= decayTick)
                    {
                        attackable.DecayMe();
                    }

                    continue;
                }

                attackable.Ai.Think();
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The thinking of {Name} ({ObjectId}) failed at game tick {Tick}; the others go on.", attackable.Name, attackable.ObjectId, now);
            }
        }
    }
}
