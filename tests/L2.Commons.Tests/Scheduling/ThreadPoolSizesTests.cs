using FluentAssertions;
using L2.Commons.Scheduling;
using Xunit;

namespace L2.Commons.Tests.Scheduling;

public sealed class ThreadPoolSizesTests
{
    [Fact]
    public void Automatic_sizes_follow_the_processor_count_and_enable_the_priority_pool()
    {
        ThreadPoolSizes.Resolve(-1, -1, processorCount: 4).Should().Be(new ThreadPoolSizes(16, 8, 4));
    }

    [Fact]
    public void Login_sizes_of_two_leave_no_priority_pool()
    {
        ThreadPoolSizes.Resolve(2, 2, processorCount: 4).Should().Be(new ThreadPoolSizes(2, 2, 0));
    }

    [Fact]
    public void Priority_pool_never_drops_below_two_workers()
    {
        ThreadPoolSizes.Resolve(5, 3, processorCount: 1).Priority.Should().Be(2);
    }

    [Fact]
    public void A_non_positive_setting_is_automatic()
    {
        ThreadPoolSizes.Resolve(0, 0, processorCount: 1).Should().Be(new ThreadPoolSizes(4, 2, 0));
    }
}
