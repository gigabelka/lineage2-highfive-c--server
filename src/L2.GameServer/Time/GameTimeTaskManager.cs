#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/taskmanagers/GameTimeTaskManager.java (the tick, the day and the night) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Time;

/// <summary>
/// The in-game clock. It counts ticks of 100 ms from local midnight of the day the server started. One in-game day lasts four real
/// hours (six in-game days in one real day), so one in-game minute is ten real seconds. Movement and the AI timeouts use the tick as
/// their time source; <see cref="NowMs"/> reads the same clock as a wall-clock time for the stamps that outlive a session.
/// </summary>
/// <remarks>
/// The reference runs the clock on its own thread and sleeps between ticks. Here the clock is a periodic task on the scheduler, and
/// <see cref="Tick"/> is the only writer of the values, so a test can advance the clock by calling it.
/// </remarks>
public sealed class GameTimeTaskManager : IDisposable
{
    /// <summary>Ticks per real second.</summary>
    public const int TicksPerSecond = 10;

    /// <summary>Real milliseconds per tick.</summary>
    public const int MillisInTick = 1000 / TicksPerSecond;

    /// <summary>In-game days per real day.</summary>
    public const int IgDaysPerDay = 6;

    /// <summary>Real milliseconds per in-game day.</summary>
    public const int MillisPerIgDay = 3600000 * 24 / IgDaysPerDay;

    /// <summary>Ticks per in-game day, which is 1440 in-game minutes.</summary>
    public const int TicksPerIgDay = MillisPerIgDay / MillisInTick;

    /// <summary>The night lasts from the first in-game hour up to this one.</summary>
    public const int NightEndsAtHour = 6;

    private readonly IScheduler _scheduler;
    private readonly TimeProvider _time;
    private readonly ILogger<GameTimeTaskManager> _logger;
    private readonly DateTimeOffset _referenceTime;
    private IScheduledTask? _task;

    public GameTimeTaskManager(IScheduler scheduler, TimeProvider time, ILogger<GameTimeTaskManager> logger)
    {
        _scheduler = scheduler;
        _time = time;
        _logger = logger;
        var now = time.GetLocalNow();
        _referenceTime = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset);
    }

    /// <summary>The tick of the last update. Movement compares it with its own timestamps.</summary>
    public int GameTicks { get; private set; }

    /// <summary>The in-game minute of the day, from 0 to 1439.</summary>
    public int GameTime { get; private set; }

    public int GameHour => GameTime / 60;

    public int GameMinute => GameTime % 60;

    public bool IsNight { get; private set; }

    /// <summary>Raised when the night starts (true) or ends (false).</summary>
    public event Action<bool>? NightChanged;

    /// <summary>Reads the clock once, then runs it every tick.</summary>
    public void Start()
    {
        Tick();
        _task = _scheduler.SchedulePriorityAtFixedRate(Tick, TimeSpan.FromMilliseconds(MillisInTick), TimeSpan.FromMilliseconds(MillisInTick));
    }

    /// <summary>
    /// The real clock, in milliseconds since the epoch. The game tick is the time of the world; the item reuse reads this one as well, because its stamps
    /// are kept as wall-clock times and have to survive the character leaving the world.
    /// </summary>
    public long NowMs => _time.GetUtcNow().ToUnixTimeMilliseconds();

    public void Stop() => _task?.Cancel();

    public void Dispose() => Stop();

    /// <summary>Reads the real clock and publishes the values of this tick.</summary>
    internal void Tick()
    {
        var elapsedTicks = (_time.GetUtcNow() - _referenceTime).Ticks / (TimeSpan.TicksPerMillisecond * MillisInTick);
        GameTicks = unchecked((int)elapsedTicks);
        GameTime = (GameTicks % TicksPerIgDay) / MillisInTick;

        var night = GameHour < NightEndsAtHour;
        if (night == IsNight)
        {
            return;
        }

        IsNight = night;
        _logger.LogDebug("In-game night {State} at {Hour:D2}:{Minute:D2}.", night ? "started" : "ended", GameHour, GameMinute);
        NightChanged?.Invoke(night);
    }
}
