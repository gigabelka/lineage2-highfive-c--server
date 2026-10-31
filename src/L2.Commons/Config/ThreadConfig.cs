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
