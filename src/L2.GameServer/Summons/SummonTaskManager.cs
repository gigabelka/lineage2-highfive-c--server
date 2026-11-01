#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/instance/Servitor.java (the life time and the item interval, which the reference runs on a task of its own every five seconds) and taskmanagers/DecayTaskManager.java (the removal of a dead summon's corpse) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;
using L2.GameServer.Actors;
using L2.GameServer.Time;
using L2.GameServer.World;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Summons;

/// <summary>
/// Runs the summons of the characters once per game tick: a living summon thinks, a servitor spends its time and takes its item at each interval, and a dead
/// summon's corpse leaves the world when its decay time has passed. The summons are found through the characters in the world, so a summon whose owner has
/// left the world is not run, and it is removed with the owner.
/// </summary>
public sealed class SummonTaskManager(IScheduler scheduler, WorldRegistry world, ILogger<SummonTaskManager> logger) : IDisposable
{
    /// <summary>The period of the task: one game tick.</summary>
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick);

    private IScheduledTask? _task;

    /// <summary>Starts the task at the game tick.</summary>
    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    /// <summary>Stops the task.</summary>
    public void Stop() => _task?.Cancel();

    /// <summary>Stops the task.</summary>
    public void Dispose() => Stop();

    /// <summary>
    /// Runs each summon of the characters in the world once. A summon that fails is logged, and the others go on. A servitor that must leave, because its
    /// time has run out or its owner has no item for its interval, is taken out of the world.
    /// </summary>
    internal void Tick()
    {
        foreach (var player in world.Players.ToArray())
        {
            if (player.Summon is not { } summon)
            {
                continue;
            }

            try
            {
                RunSummon(summon);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "The summon {Name} ({ObjectId}) of {Owner} failed; the others go on.", summon.Name, summon.ObjectId, player.Name);
            }
        }
    }

    private void RunSummon(Summon summon)
    {
        if (summon.IsDead)
        {
            if (summon.DecayTick is { } decayTick && world.Clock.GameTicks >= decayTick)
            {
                summon.UnSummon();
            }

            return;
        }

        if (!summon.IsSpawned)
        {
            return;
        }

        if (summon is Servitor servitor && !servitor.Age(GameTimeTaskManager.MillisInTick))
        {
            summon.UnSummon();
            return;
        }

        summon.Ai.Think();
    }
}
