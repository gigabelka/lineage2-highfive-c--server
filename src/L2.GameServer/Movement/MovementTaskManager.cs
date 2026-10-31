#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/taskmanagers/MovementTaskManager.java (the periodic update of the moving creatures) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;
using L2.GameServer.Actors;
using L2.GameServer.Time;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Movement;

/// <summary>
/// Moves every moving creature one step per game tick, and reports the ones that arrived. The reference splits the creatures into
/// pools, one scheduled task per pool, to spread the work over threads; the port has one task. The reference runs players every
/// 50 ms and the rest every 100 ms. Here every creature is updated every 100 ms, the game tick, which is the resolution the position
/// integration uses anyway.
/// </summary>
public sealed class MovementTaskManager(IScheduler scheduler, ILogger<MovementTaskManager> logger) : IDisposable
{
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick);

    private readonly object _gate = new();
    private readonly HashSet<Creature> _moving = [];
    private IScheduledTask? _task;

    /// <summary>The number of creatures that are moving now.</summary>
    public int MovingCount
    {
        get
        {
            lock (_gate)
            {
                return _moving.Count;
            }
        }
    }

    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    public void Stop() => _task?.Cancel();

    public void Dispose() => Stop();

    internal void Register(Creature creature)
    {
        lock (_gate)
        {
            _moving.Add(creature);
        }
    }

    internal void Unregister(Creature creature)
    {
        lock (_gate)
        {
            _moving.Remove(creature);
        }
    }

    /// <summary>Updates every moving creature once. A creature that fails is logged and its move is cancelled; the others go on.</summary>
    internal void Tick()
    {
        Creature[] moving;
        lock (_gate)
        {
            moving = [.. _moving];
        }

        foreach (var creature in moving)
        {
            try
            {
                if (creature.UpdatePosition())
                {
                    Unregister(creature);
                    creature.RaiseArrived();
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Position update of {Name} ({ObjectId}) failed; its move is cancelled.", creature.Name, creature.ObjectId);
                Unregister(creature);
                creature.StopMove();
            }
        }
    }
}
