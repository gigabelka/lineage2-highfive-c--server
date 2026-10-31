namespace L2.Commons.Scheduling;

/// <summary>
/// Runs work on the server's worker threads after a delay, or repeatedly. Replaces the reference
/// server's static <c>ThreadPool</c>.
/// </summary>
/// <remarks>
/// Delays below zero run immediately. Delays above 100 years are clamped to 100 years and logged.
/// A periodic task never overlaps itself: its next run is armed only after the current run ends.
/// An exception in a task is logged and does not stop a periodic task.
/// </remarks>
public interface IScheduler
{
    /// <summary>Runs <paramref name="action"/> once, on a scheduled worker, after <paramref name="delay"/>.</summary>
    IScheduledTask Schedule(Action action, TimeSpan delay);

    /// <summary>
    /// Runs <paramref name="action"/> every <paramref name="period"/>, starting after
    /// <paramref name="initialDelay"/>. Times are fixed to the schedule, not to the end of the
    /// previous run, so the rate does not drift. A run that overruns its slot is followed
    /// immediately, not skipped.
    /// </summary>
    IScheduledTask ScheduleAtFixedRate(Action action, TimeSpan initialDelay, TimeSpan period);

    /// <summary>
    /// As <see cref="ScheduleAtFixedRate"/>, but on the high-priority workers when they exist.
    /// Otherwise it runs on the ordinary scheduled workers.
    /// </summary>
    IScheduledTask SchedulePriorityAtFixedRate(Action action, TimeSpan initialDelay, TimeSpan period);

    /// <summary>Runs <paramref name="action"/> as soon as a worker is free.</summary>
    void Execute(Action action);
}

/// <summary>Handle to a scheduled task.</summary>
public interface IScheduledTask
{
    /// <summary>True after <see cref="Cancel"/>, or after the scheduler is disposed.</summary>
    bool IsCancelled { get; }

    /// <summary>Stops future runs. A run already in progress is not interrupted.</summary>
    void Cancel();
}
