using FluentAssertions;
using L2.LoginServer.Security;
using Xunit;

namespace L2.LoginServer.Tests.Security;

public sealed class FailedLoginTrackerTests
{
    [Fact]
    public void Reaching_the_threshold_asks_for_a_ban_and_starts_the_count_again()
    {
        var tracker = new FailedLoginTracker();

        tracker.RecordFailure("10.0.0.1", threshold: 2).Should().BeFalse();
        tracker.RecordFailure("10.0.0.1", threshold: 2).Should().BeTrue();
        tracker.RecordFailure("10.0.0.1", threshold: 2).Should().BeFalse("the count was cleared at the ban");
    }

    [Fact]
    public void A_success_clears_the_count()
    {
        var tracker = new FailedLoginTracker();
        tracker.RecordFailure("10.0.0.1", threshold: 2);

        tracker.Reset("10.0.0.1");

        tracker.RecordFailure("10.0.0.1", threshold: 2).Should().BeFalse();
    }
}
