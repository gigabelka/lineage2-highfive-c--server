// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/config/ThreadConfig.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;

namespace L2.Commons.Config;

/// <summary>Typed view of <c>Threads.ini</c>. The sizes are resolved against the processor count at startup.</summary>
public sealed record ThreadConfig(int ScheduledThreadPoolSize, int InstantThreadPoolSize)
{
    public static ThreadConfig From(IniConfigReader ini) => new(
        ScheduledThreadPoolSize: ini.GetInt("ScheduledThreadPoolSize", -1),
        InstantThreadPoolSize: ini.GetInt("InstantThreadPoolSize", -1));

    public ThreadPoolSizes Resolve(int processorCount) =>
        ThreadPoolSizes.Resolve(ScheduledThreadPoolSize, InstantThreadPoolSize, processorCount);
}
