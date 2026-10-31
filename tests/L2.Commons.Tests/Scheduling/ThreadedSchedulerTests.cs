using System.Collections.Concurrent;
using FluentAssertions;
using L2.Commons.Scheduling;
using L2.Commons.Tests.Support;
using Microsoft.Extensions.Logging;
using Xunit;

namespace L2.Commons.Tests.Scheduling;

/// <remarks>
/// These tests use the system clock with millisecond delays. A fake clock fires timers
/// synchronously on the caller's thread, which races with the scheduler's re-arming on a worker;
/// the real clock avoids that and keeps the assertions honest.
/// </remarks>
public sealed class ThreadedSchedulerTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    private readonly CapturingLogger<ThreadedScheduler> _logger = new();
    private readonly List<ThreadedScheduler> _schedulers = [];

    public void Dispose()
    {
        foreach (var scheduler in _schedulers)
        {
            scheduler.Dispose();
        }
    }

    [Fact]
    public async Task Schedule_runs_the_task_once_after_the_delay()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));
        var runs = 0;
        var done = new TaskCompletionSource();

        scheduler.Schedule(() =>
        {
            Interlocked.Increment(ref runs);
            done.TrySetResult();
        }, TimeSpan.FromMilliseconds(30));

        await done.Task.WaitAsync(Patience);
        await Task.Delay(100);
        runs.Should().Be(1);
    }

    [Fact]
    public async Task A_negative_delay_runs_immediately()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));
        var done = new TaskCompletionSource();

        scheduler.Schedule(() => done.TrySetResult(), TimeSpan.FromDays(-1));

        await done.Task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Fixed_rate_task_repeats_until_cancelled()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));
        var runs = 0;
        var threeRuns = new TaskCompletionSource();

        var task = scheduler.ScheduleAtFixedRate(() =>
        {
            if (Interlocked.Increment(ref runs) == 3)
            {
                threeRuns.TrySetResult();
            }
        }, TimeSpan.Zero, TimeSpan.FromMilliseconds(15));

        await threeRuns.Task.WaitAsync(Patience);
        task.Cancel();
        var atCancel = Volatile.Read(ref runs);
        await Task.Delay(100);

        task.IsCancelled.Should().BeTrue();
        Volatile.Read(ref runs).Should().BeLessThanOrEqualTo(atCancel + 1, "a run already started may finish");
    }

    [Fact]
    public async Task A_periodic_task_never_overlaps_itself()
    {
        var scheduler = Create(new ThreadPoolSizes(4, 2, 0));
        var running = 0;
        var maxConcurrent = 0;
        var runs = 0;
        var enough = new TaskCompletionSource();

        scheduler.ScheduleAtFixedRate(() =>
        {
            var now = Interlocked.Increment(ref running);
            InterlockedMax(ref maxConcurrent, now);
            Thread.Sleep(30);
            Interlocked.Decrement(ref running);
            if (Interlocked.Increment(ref runs) == 4)
            {
                enough.TrySetResult();
            }
        }, TimeSpan.Zero, TimeSpan.FromMilliseconds(5));

        await enough.Task.WaitAsync(Patience);
        maxConcurrent.Should().Be(1);
    }

    [Fact]
    public async Task A_throwing_periodic_task_keeps_running_and_is_logged()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));
        var runs = 0;
        var secondRun = new TaskCompletionSource();

        scheduler.ScheduleAtFixedRate(() =>
        {
            if (Interlocked.Increment(ref runs) == 1)
            {
                throw new InvalidOperationException("first run fails");
            }

            secondRun.TrySetResult();
        }, TimeSpan.Zero, TimeSpan.FromMilliseconds(15));

        await secondRun.Task.WaitAsync(Patience);
        _logger.Entries.Should().Contain(entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Priority_task_runs_on_the_priority_pool_when_it_exists()
    {
        var scheduler = Create(new ThreadPoolSizes(8, 8, 2));
        var threadName = await RunOnceAsync(action => scheduler.SchedulePriorityAtFixedRate(action, TimeSpan.Zero, TimeSpan.FromSeconds(10)));

        threadName.Should().StartWith("L2 Priority");
    }

    [Fact]
    public async Task Priority_task_falls_back_to_the_scheduled_pool_when_there_is_no_priority_pool()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));
        var threadName = await RunOnceAsync(action => scheduler.SchedulePriorityAtFixedRate(action, TimeSpan.Zero, TimeSpan.FromSeconds(10)));

        threadName.Should().StartWith("L2 Scheduled");
    }

    [Fact]
    public async Task Execute_runs_on_the_instant_pool()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));
        var done = new TaskCompletionSource<string>();

        scheduler.Execute(() => done.TrySetResult(Thread.CurrentThread.Name ?? string.Empty));

        (await done.Task.WaitAsync(Patience)).Should().StartWith("L2 Instant");
    }

    [Fact]
    public void Dispose_drops_pending_tasks_and_rejects_new_ones()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));
        var runs = 0;
        scheduler.Schedule(() => Interlocked.Increment(ref runs), TimeSpan.FromMilliseconds(200));

        scheduler.Dispose();
        scheduler.Execute(() => Interlocked.Increment(ref runs));
        Thread.Sleep(400);

        Volatile.Read(ref runs).Should().Be(0);
    }

    [Fact]
    public void Huge_delay_is_accepted_and_the_task_can_still_be_cancelled()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));

        var task = scheduler.Schedule(() => { }, TimeSpan.MaxValue);
        task.Cancel();

        task.IsCancelled.Should().BeTrue();
        _logger.Warnings.Should().ContainSingle().Which.Should().Contain("clamped");
    }

    [Fact]
    public void Cancelling_most_of_a_large_heap_compacts_it()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));
        var tasks = Enumerable.Range(0, 200)
            .Select(_ => scheduler.Schedule(() => { }, TimeSpan.FromHours(1)))
            .ToList();

        foreach (var task in tasks.Take(150))
        {
            task.Cancel();
        }

        scheduler.QueuedCount.Should().BeLessThan(200);
        scheduler.QueuedCount.Should().BeGreaterThanOrEqualTo(50);
    }

    [Fact]
    public void Fixed_rate_period_must_be_positive()
    {
        var scheduler = Create(new ThreadPoolSizes(2, 2, 0));

        var act = () => scheduler.ScheduleAtFixedRate(() => { }, TimeSpan.Zero, TimeSpan.Zero);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    private ThreadedScheduler Create(ThreadPoolSizes sizes)
    {
        var scheduler = new ThreadedScheduler(sizes, TimeProvider.System, _logger);
        _schedulers.Add(scheduler);
        return scheduler;
    }

    private static async Task<string> RunOnceAsync(Func<Action, IScheduledTask> schedule)
    {
        var done = new TaskCompletionSource<string>();
        var task = schedule(() => done.TrySetResult(Thread.CurrentThread.Name ?? string.Empty));
        try
        {
            return await done.Task.WaitAsync(Patience);
        }
        finally
        {
            task.Cancel();
        }
    }

    private static void InterlockedMax(ref int target, int candidate)
    {
        int seen;
        do
        {
            seen = Volatile.Read(ref target);
            if (candidate <= seen)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref target, candidate, seen) != seen);
    }
}
