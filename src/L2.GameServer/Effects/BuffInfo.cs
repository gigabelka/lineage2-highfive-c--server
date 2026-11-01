#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/BuffInfo.java (one skill's effects on one creature: their start, their ticks, their stat functions and their end) and java/org/l2jmobius/gameserver/mechanics/skill/BuffFinishTask.java (the end of the abnormal time) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Time;

namespace L2.GameServer.Effects;

/// <summary>
/// One skill's continuous effects on one creature, from the moment they start until they end. <see cref="AbnormalTime"/> is in seconds, as the datapack
/// writes it, and counts from <see cref="PeriodStartTicks"/>, the game tick the buff was made on; the buff ends on the first tick that is that many
/// seconds later. An effect with ticks has a timer that calls <see cref="Effect.OnActionTime"/> every <c>ticks * EffectTickRatio</c> milliseconds, and the
/// timer runs on the game tick, so a tick is rounded to the next game tick of 100 milliseconds.
/// </summary>
/// <remarks>
/// The reference ends a buff from a task that counts whole seconds, so a buff of 30 seconds ends on the tick at 30 seconds after it started. The port
/// compares the game ticks directly, which gives the same end. The buff holds no lock; its <see cref="EffectList"/> calls it under its own lock.
/// </remarks>
public sealed class BuffInfo
{
    private readonly List<Effect> _effects = [];
    private readonly List<EffectTimer> _timers = [];

    /// <summary>Makes the buff of a skill on a creature, with the abnormal time the formulas give.</summary>
    public BuffInfo(Creature effector, Creature effected, Skill skill)
    {
        Effector = effector;
        Effected = effected;
        Skill = skill;
        AbnormalTime = Formulas.CalcEffectAbnormalTime(effector, effected, skill);
        PeriodStartTicks = effected.Registry.Clock.GameTicks;
    }

    /// <summary>The creature that cast the skill.</summary>
    public Creature Effector { get; }

    /// <summary>The creature the effects are on.</summary>
    public Creature Effected { get; }

    /// <summary>The skill, at the level it was cast at.</summary>
    public Skill Skill { get; }

    /// <summary>The continuous effects of the buff, in the order the skill gives them.</summary>
    public IReadOnlyList<Effect> Effects => _effects;

    /// <summary>
    /// The abnormal time in seconds, or a value that is not positive for a buff with no time. The formulas give it, and a skill that sets its own time
    /// replaces it before the buff joins the list.
    /// </summary>
    public int AbnormalTime { get; set; }

    /// <summary>The game tick the buff was made on, from which <see cref="AbnormalTime"/> counts.</summary>
    public int PeriodStartTicks { get; }

    /// <summary>How the buff ended. It is <see cref="SkillFinishType.Normal"/> until then.</summary>
    public SkillFinishType FinishType { get; private set; } = SkillFinishType.Normal;

    /// <summary>
    /// Whether the buff is in use. A herb that is replaced by a stronger one stays on the list, not in use: its stats are gone, its effects do not act, and
    /// its time still runs.
    /// </summary>
    public bool IsInUse { get; set; } = true;

    /// <summary>Whether the buff has ended, so the list no longer holds it.</summary>
    public bool IsStopped { get; private set; }

    /// <summary>Whether the buff has an end time, or a timer on an effect.</summary>
    public bool IsTimed => AbnormalTime > 0 || _timers.Count > 0;

    /// <summary>Whether the buff's abnormal time has run out at the given game tick.</summary>
    public bool IsExpired(int nowTicks) =>
        AbnormalTime > 0 && nowTicks - PeriodStartTicks >= AbnormalTime * GameTimeTaskManager.TicksPerSecond;

    /// <summary>Whether the buff is of the abnormal type.</summary>
    public bool IsAbnormalType(AbnormalType type) => Skill.AbnormalType == type;

    /// <summary>Adds a continuous effect to the buff. Instant effects are applied at once and are not added.</summary>
    public void AddEffect(Effect effect) => _effects.Add(effect);

    /// <summary>
    /// Starts the buff: the start of each effect, a timer for each effect with ticks, and the stat functions of the effects. An effect that kills its
    /// creature stops here, and a dead creature gets no continuous effect except a passive one.
    /// </summary>
    public void InitializeEffects()
    {
        var now = NowMs;
        foreach (var effect in _effects)
        {
            if (effect.IsInstant || (Effected.IsDead && !Skill.IsPassive))
            {
                continue;
            }

            effect.OnStart(Effector, Effected, Skill);

            if (Effected.IsDead && !Skill.IsPassive)
            {
                continue;
            }

            if (effect.Ticks > 0)
            {
                var period = effect.Ticks * Effected.Registry.Skills.EffectTickRatio;
                _timers.Add(new EffectTimer(effect, period, now + period));
            }

            foreach (var function in effect.CreateStatFuncs())
            {
                Effected.Stats.AddFunc(function);
            }
        }
    }

    /// <summary>Runs the timers that are due at the given game time, in milliseconds. A timer that is late runs once for each period it missed.</summary>
    public void RunDueTimers(long nowMs)
    {
        foreach (var timer in _timers.ToArray())
        {
            while (!timer.Cancelled && timer.NextDueMs <= nowMs)
            {
                timer.NextDueMs += timer.PeriodMs;
                OnTick(timer.Effect, timer);
            }
        }

        _timers.RemoveAll(timer => timer.Cancelled);
    }

    /// <summary>Stops the buff with the given finish type, and ends its effects.</summary>
    public void StopAllEffects(SkillFinishType type)
    {
        FinishType = type;
        FinishEffects();
    }

    /// <summary>Puts the stat functions of the effects back on the creature. A herb that comes back into use calls it.</summary>
    public void AddStats()
    {
        foreach (var effect in _effects)
        {
            foreach (var function in effect.CreateStatFuncs())
            {
                Effected.Stats.AddFunc(function);
            }
        }
    }

    /// <summary>Takes the stat functions of the effects and of the skill off the creature.</summary>
    public void RemoveStats()
    {
        foreach (var effect in _effects)
        {
            Effected.Stats.RemoveOwner(effect);
        }

        Effected.Stats.RemoveOwner(Skill);
    }

    /// <summary>Ends the timers, takes the stats off, and calls the exit of each continuous effect that is not instant.</summary>
    private void FinishEffects()
    {
        IsStopped = true;
        foreach (var timer in _timers)
        {
            timer.Cancelled = true;
        }

        _timers.Clear();
        RemoveStats();
        foreach (var effect in _effects.Where(effect => !effect.IsInstant))
        {
            effect.OnExit(Effector, Effected, Skill);
        }
    }

    /// <summary>
    /// Called on each tick of an effect. A running effect may act; a toggle whose effect no longer continues is removed from the list, with its timer.
    /// </summary>
    private void OnTick(Effect effect, EffectTimer timer)
    {
        var continueForever = IsInUse && effect.OnActionTime(Effector, Effected, Skill);
        if (!continueForever && Skill.IsToggle)
        {
            timer.Cancelled = true;
            Effected.Effects.StopSkillEffects(SkillFinishType.Removed, Skill);
        }
    }

    private long NowMs => (long)Effected.Registry.Clock.GameTicks * GameTimeTaskManager.MillisInTick;

    public override string ToString() => $"BuffInfo {Skill.Id}/{Skill.Level} on {Effected.ObjectId}";

    /// <summary>A timer of one effect: its period, the next time it is due, and whether it was cancelled.</summary>
    private sealed class EffectTimer(Effect effect, long periodMs, long nextDueMs)
    {
        public Effect Effect { get; } = effect;

        public long PeriodMs { get; } = periodMs;

        public long NextDueMs { get; set; } = nextDueMs;

        public bool Cancelled { get; set; }
    }
}
