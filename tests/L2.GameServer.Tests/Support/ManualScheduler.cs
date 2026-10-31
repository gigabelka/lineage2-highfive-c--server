using L2.Commons.Scheduling;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// A scheduler that runs tasks only when the test advances its clock. It has no worker threads, so the order of events is the
/// order of their due times, and a test can check the state before and after each delay.
/// </summary>
internal sealed class ManualScheduler : IScheduler
{
    private readonly List<Entry> _entries = [];
    private long _sequence;

    public TimeSpan Now { get; private set; }

    /// <summary>Tasks that are scheduled and not cancelled.</summary>
    public int PendingCount => _entries.Count(entry => !entry.IsCancelled);

    public IScheduledTask Schedule(Action action, TimeSpan delay) => Add(action, delay, period: null);

    public IScheduledTask ScheduleAtFixedRate(Action action, TimeSpan initialDelay, TimeSpan period) => Add(action, initialDelay, period);

    public IScheduledTask SchedulePriorityAtFixedRate(Action action, TimeSpan initialDelay, TimeSpan period) => Add(action, initialDelay, period);

    public void Execute(Action action) => action();

    /// <summary>Moves the clock forward and runs every task that becomes due on the way, in due-time order.</summary>
    public void Advance(TimeSpan by)
    {
        var target = Now + by;
        while (true)
        {
            var next = _entries
                .Where(entry => !entry.IsCancelled && entry.Due <= target)
                .OrderBy(entry => entry.Due)
                .ThenBy(entry => entry.Sequence)
                .FirstOrDefault();
            if (next is null)
            {
                break;
            }

            Now = next.Due;
            if (next.Period is { } period)
            {
                next.Due += period;
            }
            else
            {
                next.Cancel();
            }

            next.Action();
        }

        Now = target;
    }

    private Entry Add(Action action, TimeSpan delay, TimeSpan? period)
    {
        var entry = new Entry(action, Now + delay, period, ++_sequence);
        _entries.Add(entry);
        return entry;
    }

    private sealed class Entry(Action action, TimeSpan due, TimeSpan? period, long sequence) : IScheduledTask
    {
        public Action Action { get; } = action;

        public TimeSpan Due { get; set; } = due;

        public TimeSpan? Period { get; } = period;

        public long Sequence { get; } = sequence;

        public bool IsCancelled { get; private set; }

        public void Cancel() => IsCancelled = true;
    }
}
