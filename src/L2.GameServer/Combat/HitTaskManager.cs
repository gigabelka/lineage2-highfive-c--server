#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Creature.java (the hit timer that lands a physical attack when its delay runs out) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using L2.Commons.Scheduling;
using L2.GameServer.Actors;
using L2.GameServer.Time;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Combat;

/// <summary>
/// Lands the physical hits that are due, once per game tick. The reference schedules one timer for each attack; the port has one task, which lands the
/// hits of the creatures that asked for it. A creature leaves the task when its hit has landed, and asks again when it starts another attack.
/// </summary>
/// <remarks>
/// Before this task existed, nothing called <see cref="AttackFlow.Tick"/> in the running server, so no physical hit ever landed in the game: the attacks
/// were decided and their damage was never applied. The creatures ask through a queue that any thread may fill, as the cast task's queue does.
/// </remarks>
public sealed class HitTaskManager(IScheduler scheduler, ILogger<HitTaskManager> logger) : IDisposable
{
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick);
    private readonly ConcurrentQueue<Creature> _pending = new();
    private readonly HashSet<Creature> _attackers = [];
    private IScheduledTask? _task;

    /// <summary>The number of creatures the task holds. It is read by the task's own thread, or by a test when the task is not started.</summary>
    internal int AttackerCount => _attackers.Count;

    /// <summary>Starts the task at the game tick.</summary>
    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    /// <summary>Stops the task.</summary>
    public void Stop() => _task?.Cancel();

    /// <summary>Stops the task.</summary>
    public void Dispose() => Stop();

    /// <summary>Asks the task to land the pending hit of a creature. Any thread may ask; the creature is added when the task next runs.</summary>
    internal void Enqueue(Creature attacker) => _pending.Enqueue(attacker);

    /// <summary>
    /// Lands the hits that are due at the current game tick. A hit that fails is logged and the creature is left out, so the others go on. A creature with
    /// no hit pending is taken off the task.
    /// </summary>
    internal void Tick()
    {
        while (_pending.TryDequeue(out var pending))
        {
            _attackers.Add(pending);
        }

        foreach (var attacker in _attackers.ToArray())
        {
            try
            {
                AttackFlow.Tick(attacker);
                if (attacker.Attacks.Hit is null)
                {
                    _attackers.Remove(attacker);
                }
            }
            catch (Exception exception)
            {
                _attackers.Remove(attacker);
                logger.LogWarning(exception, "The hit of {Name} ({ObjectId}) failed; the others go on.", attacker.Name, attacker.ObjectId);
            }
        }
    }
}
