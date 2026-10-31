// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/config/ThreadConfig.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.Commons.Scheduling;

/// <summary>Worker counts for the three pools, resolved from <c>Threads.ini</c>.</summary>
/// <param name="Scheduled">Workers for scheduled and periodic tasks.</param>
/// <param name="Instant">Workers for <see cref="IScheduler.Execute"/>.</param>
/// <param name="Priority">High-priority workers. Zero means there is no such pool.</param>
public readonly record struct ThreadPoolSizes(int Scheduled, int Instant, int Priority)
{
    /// <summary>
    /// A setting of zero or below means automatic: four workers per processor for the scheduled
    /// pool, two for the instant pool. The reference server only treats <c>-1</c> as automatic.
    /// The high-priority pool exists only when both other pools have more than two workers, and
    /// then has <c>max(2, scheduled / 4)</c> workers.
    /// </summary>
    public static ThreadPoolSizes Resolve(int scheduledSetting, int instantSetting, int processorCount)
    {
        var scheduled = scheduledSetting > 0 ? scheduledSetting : processorCount * 4;
        var instant = instantSetting > 0 ? instantSetting : processorCount * 2;
        var priority = scheduled > 2 && instant > 2 ? Math.Max(2, scheduled / 4) : 0;
        return new ThreadPoolSizes(scheduled, instant, priority);
    }
}
