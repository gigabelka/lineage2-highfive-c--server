// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/threads/ThreadPool.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace L2.Commons.Scheduling;

/// <summary>
/// <see cref="IScheduler"/> on dedicated worker threads. One heap of pending tasks is driven by a
/// single <see cref="ITimer"/>, which is re-armed for the earliest due task. Due tasks are handed
/// to a worker pool through a blocking queue.
/// </summary>
/// <remarks>
/// The timer is armed for at most one day at a time, because <see cref="System.Threading.Timer"/>
/// rejects longer waits. Shutdown is abrupt, as in the reference <c>shutdownNow</c>: queued work is
/// dropped and running work is not interrupted. Worker threads are background threads, so a host
/// that exits without disposing the scheduler does not hang.
/// </remarks>
public sealed class ThreadedScheduler : IScheduler, IDisposable
{
    private static readonly TimeSpan MaximumDelay = TimeSpan.FromDays(365.25 * 100);
    private static readonly TimeSpan MaximumTimerWait = TimeSpan.FromDays(1);

    // Compaction only pays off once the heap is large; below this size lazy removal is cheaper.
    private const int CompactionThreshold = 64;

    private readonly object _gate = new();
    private readonly PriorityQueue<Entry, (long Due, long Sequence)> _queue = new();
    private readonly TimeProvider _time;
    private readonly long _frequency;
    private readonly ILogger<ThreadedScheduler> _logger;
    private readonly ITimer _timer;
    private readonly WorkerPool _scheduledPool;
    private readonly WorkerPool? _priorityPool;
    private readonly WorkerPool _instantPool;
    private long _sequence;
    private int _cancelledQueued;
    private bool _disposed;

    public ThreadedScheduler(ThreadPoolSizes sizes, TimeProvider time, ILogger<ThreadedScheduler> logger)
    {
        _time = time;
        _frequency = time.TimestampFrequency;
        _logger = logger;
        _scheduledPool = new WorkerPool("L2 Scheduled", sizes.Scheduled, ThreadPriority.Normal, logger);
        _priorityPool = sizes.Priority > 0 ? new WorkerPool("L2 Priority", sizes.Priority, ThreadPriority.AboveNormal, logger) : null;
        _instantPool = new WorkerPool("L2 Instant", sizes.Instant, ThreadPriority.Normal, logger);
        _timer = time.CreateTimer(OnTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Number of tasks in the heap, including cancelled ones not yet removed. For tests.</summary>
    internal int QueuedCount
    {
        get
        {
            lock (_gate)
            {
                return _queue.Count;
            }
        }
    }

    public IScheduledTask Schedule(Action action, TimeSpan delay) =>
        Add(action, delay, period: TimeSpan.Zero, priority: false);

    public IScheduledTask ScheduleAtFixedRate(Action action, TimeSpan initialDelay, TimeSpan period) =>
        Add(action, initialDelay, RequirePositive(period), priority: false);

    public IScheduledTask SchedulePriorityAtFixedRate(Action action, TimeSpan initialDelay, TimeSpan period) =>
        Add(action, initialDelay, RequirePositive(period), priority: true);

    public void Execute(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!_instantPool.TryEnqueue(action))
        {
            _logger.LogDebug("Scheduler is shut down; an instant task was dropped.");
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (var (entry, _) in _queue.UnorderedItems)
            {
                entry.MarkCancelled();
            }

            _queue.Clear();
            _cancelledQueued = 0;
            _timer.Dispose();
        }

        _scheduledPool.Stop();
        _priorityPool?.Stop();
        _instantPool.Stop();
    }

    private static TimeSpan RequirePositive(TimeSpan period)
    {
        if (period <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(period), period, "A fixed-rate period must be positive.");
        }

        return period;
    }

    private Entry Add(Action action, TimeSpan delay, TimeSpan period, bool priority)
    {
        ArgumentNullException.ThrowIfNull(action);
        var clampedDelay = ClampDelay(delay);
        var entry = new Entry(this, action, period == TimeSpan.Zero ? 0 : ToTimestamp(period), priority);

        lock (_gate)
        {
            if (_disposed)
            {
                entry.MarkCancelled();
                return entry;
            }

            entry.Due = _time.GetTimestamp() + ToTimestamp(clampedDelay);
            entry.Sequence = ++_sequence;
            Push(entry);
            ArmTimer();
        }

        return entry;
    }

    private TimeSpan ClampDelay(TimeSpan delay)
    {
        if (delay < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        if (delay <= MaximumDelay)
        {
            return delay;
        }

        _logger.LogWarning("Scheduled delay {Delay} exceeds 100 years; clamped.", delay);
        return MaximumDelay;
    }

    private long ToTimestamp(TimeSpan span) => (long)(span.TotalSeconds * _frequency);

    private void Push(Entry entry)
    {
        _queue.Enqueue(entry, (entry.Due, entry.Sequence));
        entry.Queued = true;
    }

    private void OnTimer(object? state)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            var now = _time.GetTimestamp();
            while (_queue.TryPeek(out var entry, out var key) && key.Due <= now)
            {
                _queue.Dequeue();
                entry.Queued = false;
                if (entry.IsCancelled)
                {
                    _cancelledQueued--;
                    continue;
                }

                var pool = entry.Priority && _priorityPool is not null ? _priorityPool : _scheduledPool;
                pool.Enqueue(() => Run(entry));
            }

            ArmTimer();
        }
    }

    private void Run(Entry entry)
    {
        try
        {
            entry.Work();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "A scheduled task failed; its schedule continues.");
        }

        if (entry.Period == 0)
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed || entry.IsCancelled)
            {
                return;
            }

            entry.Due += entry.Period;
            entry.Sequence = ++_sequence;
            Push(entry);
            ArmTimer();
        }
    }

    private void Cancel(Entry entry)
    {
        lock (_gate)
        {
            if (entry.IsCancelled)
            {
                return;
            }

            entry.MarkCancelled();
            if (entry.Queued)
            {
                _cancelledQueued++;
                Compact();
            }

            ArmTimer();
        }
    }

    /// <summary>Drops cancelled entries once they make up more than half of a large heap.</summary>
    private void Compact()
    {
        if (_queue.Count < CompactionThreshold || _cancelledQueued * 2 <= _queue.Count)
        {
            return;
        }

        var live = new List<(Entry Entry, (long Due, long Sequence) Key)>(_queue.Count - _cancelledQueued);
        foreach (var (entry, key) in _queue.UnorderedItems)
        {
            if (entry.IsCancelled)
            {
                entry.Queued = false;
            }
            else
            {
                live.Add((entry, key));
            }
        }

        _queue.Clear();
        foreach (var (entry, key) in live)
        {
            _queue.Enqueue(entry, key);
        }

        _cancelledQueued = 0;
    }

    private void ArmTimer()
    {
        if (_queue.Count == 0)
        {
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        _queue.TryPeek(out _, out var key);
        var wait = TimeSpan.FromSeconds(Math.Max(0, key.Due - _time.GetTimestamp()) / (double)_frequency);
        _timer.Change(wait > MaximumTimerWait ? MaximumTimerWait : wait, Timeout.InfiniteTimeSpan);
    }

    private sealed class Entry(ThreadedScheduler owner, Action work, long period, bool priority) : IScheduledTask
    {
        private volatile bool _cancelled;

        public Action Work { get; } = work;

        /// <summary>Repeat interval in timestamp units; zero for a one-shot task.</summary>
        public long Period { get; } = period;

        public bool Priority { get; } = priority;

        // The fields below are read and written only under the scheduler's gate.
        public long Due { get; set; }

        public long Sequence { get; set; }

        public bool Queued { get; set; }

        public bool IsCancelled => _cancelled;

        public void Cancel() => owner.Cancel(this);

        public void MarkCancelled() => _cancelled = true;
    }

    /// <summary>
    /// A fixed set of named threads draining one blocking queue. <see cref="Stop"/> wakes every
    /// thread through <c>CompleteAdding</c>; a thread that wakes after stop drops the work it took,
    /// so queued work is abandoned rather than drained.
    /// </summary>
    private sealed class WorkerPool
    {
        private readonly BlockingCollection<Action> _items = [];
        private volatile bool _stopped;

        public WorkerPool(string name, int size, ThreadPriority priority, ILogger logger)
        {
            for (var i = 0; i < size; i++)
            {
                var thread = new Thread(() => Work(logger))
                {
                    Name = $"{name} {i + 1}",
                    IsBackground = true,
                    Priority = priority,
                };
                thread.Start();
            }
        }

        public void Enqueue(Action action)
        {
            if (!TryEnqueue(action))
            {
                throw new InvalidOperationException("The worker pool is stopped.");
            }
        }

        public bool TryEnqueue(Action action) => !_stopped && _items.TryAdd(action);

        public void Stop()
        {
            _stopped = true;
            _items.CompleteAdding();
        }

        private void Work(ILogger logger)
        {
            foreach (var action in _items.GetConsumingEnumerable())
            {
                if (_stopped)
                {
                    return;
                }

                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "A worker task failed.");
                }
            }
        }
    }
}
