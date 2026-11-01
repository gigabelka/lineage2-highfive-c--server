#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/status/CreatureStatus.java and PlayerStatus.java (the regeneration task: startHpMpRegeneration, stopHpMpRegeneration and doRegeneration), with the period of Formulas.getRegeneratePeriod (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.World;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Actors;

/// <summary>
/// Regenerates the creatures of the world: a character gets back HP, MP and CP, and a monster its HP and MP, every three seconds while a vital is below its
/// maximum. The amount of each step is <see cref="Formulas.CalcHpRegen"/>, <see cref="Formulas.CalcMpRegen"/> and <see cref="Formulas.CalcCpRegen"/>, which
/// read the posture, the calculators and the rates.
/// </summary>
/// <remarks>
/// The reference runs one task for each creature: it starts when one of the creature's vitals drops below the maximum, it is also started for each
/// attackable when its region turns active, and it stops when every vital is full. The port has one task for the whole world, which runs every game tick
/// and keeps the tick at which each creature is due. The three seconds are counted from the moment the creature was first seen below its maximum, which is
/// the moment the reference's task is started within a game tick; a creature that reaches its maximum is forgotten and counts afresh when it drops again.
/// The reference's broadcast of the status update is not written, because the port has no status-update packet.
/// </remarks>
public sealed class RegenerationTaskManager(IScheduler scheduler, GameTimeTaskManager clock, WorldRegistry world, ILogger<RegenerationTaskManager> logger) : IDisposable
{
    /// <summary>The period of the task: one game tick, so that each creature's due tick is read at the reference's resolution.</summary>
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick);

    /// <summary>The regeneration period in game ticks: three seconds, as <see cref="Formulas.HpRegeneratePeriod"/>.</summary>
    private static readonly int RegenerateTicks = Formulas.HpRegeneratePeriod / GameTimeTaskManager.MillisInTick;

    private readonly Dictionary<Creature, int> _dueTicks = [];
    private IScheduledTask? _task;

    /// <summary>The number of creatures waiting for their next regeneration. It is read by the task's own thread, or by a test when the task is not started.</summary>
    internal int PendingCount => _dueTicks.Count;

    /// <summary>Starts the task at the game tick.</summary>
    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    /// <summary>Stops the task.</summary>
    public void Stop() => _task?.Cancel();

    /// <summary>Stops the task.</summary>
    public void Dispose() => Stop();

    /// <summary>
    /// Runs the regeneration of every creature once at the current game tick. A creature that is dead or full is forgotten; a creature seen below a vital for
    /// the first time is given its due tick, and one whose due tick has come is regenerated. A creature that fails is logged and forgotten, so the others go on.
    /// </summary>
    internal void Tick()
    {
        var now = clock.GameTicks;
        foreach (var obj in world.Objects)
        {
            if (obj is not Creature creature)
            {
                continue;
            }

            try
            {
                Run(creature, now);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _dueTicks.Remove(creature);
                logger.LogWarning(exception, "The regeneration of {Name} ({ObjectId}) failed at game tick {Tick}; the others go on.", creature.Name, creature.ObjectId, now);
            }
        }

        // A creature that left the world while it waited for its next tick is forgotten, so the set does not grow with the objects that come and go.
        foreach (var creature in _dueTicks.Keys.ToArray())
        {
            if (!creature.IsSpawned)
            {
                _dueTicks.Remove(creature);
            }
        }
    }

    private void Run(Creature creature, int now)
    {
        if (creature.IsDead || AtMaximum(creature))
        {
            _dueTicks.Remove(creature);
            return;
        }

        if (!_dueTicks.TryGetValue(creature, out var due))
        {
            // The reference starts its task now and regenerates after one period, so the first step of a creature is three seconds after it dropped.
            _dueTicks[creature] = now + RegenerateTicks;
            return;
        }

        if (now < due)
        {
            return;
        }

        Regenerate(creature);
        _dueTicks[creature] = now + RegenerateTicks;
    }

    /// <summary>
    /// Whether every vital is at its maximum, which is where the reference's setters stop the task. A monster and a summon have no CP. The comparison is with
    /// the maximum itself, not with the recoverable maximum the step is checked against, as the reference's <c>setCurrentHp</c> clears its flag at the maximum.
    /// </summary>
    private static bool AtMaximum(Creature creature) =>
        creature.CurrentHp >= creature.MaxHp &&
        creature.CurrentMp >= creature.MaxMp &&
        (creature is not Player player || player.CurrentCp >= player.MaxCp);

    /// <summary>
    /// One step of the regeneration: each vital below its recoverable maximum is raised by its formula and clamped at its maximum, as the reference's
    /// <c>doRegeneration</c> does through its setters. The formula values are the reference's per-tick amounts.
    /// </summary>
    private static void Regenerate(Creature creature)
    {
        if (creature is Player player && player.CurrentCp < player.MaxRecoverableCp)
        {
            player.CurrentCp = Math.Min(player.CurrentCp + Formulas.CalcCpRegen(player), player.MaxCp);
        }

        if (creature.CurrentHp < creature.MaxRecoverableHp)
        {
            creature.CurrentHp = Math.Min(creature.CurrentHp + Formulas.CalcHpRegen(creature), creature.MaxHp);
        }

        if (creature.CurrentMp < creature.MaxRecoverableMp)
        {
            creature.CurrentMp = Math.Min(creature.CurrentMp + Formulas.CalcMpRegen(creature), creature.MaxMp);
        }
    }
}
