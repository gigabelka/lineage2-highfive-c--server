using FluentAssertions;
using L2.GameServer.Administration;
using L2.GameServer.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>The scheduled stop: the schedule, its replacement, its abort, and the stop itself at a zero delay.</summary>
public sealed class GameShutdownTests
{
    [Fact]
    public void A_schedule_is_kept_until_it_runs_or_is_aborted()
    {
        using var lifetime = new FakeHostLifetime();
        var shutdown = new GameShutdown(lifetime, TimeProvider.System, NullLogger<GameShutdown>.Instance);

        var message = shutdown.Schedule(3600, restart: false);

        message.Should().Contain("3600");
        shutdown.IsScheduled.Should().BeTrue();
        shutdown.Seconds.Should().Be(3600);

        shutdown.Abort().Should().Contain("aborted");
        shutdown.IsScheduled.Should().BeFalse();
        lifetime.StopsRequested.Should().Be(0);
    }

    [Fact]
    public void A_second_schedule_replaces_the_first()
    {
        using var lifetime = new FakeHostLifetime();
        var shutdown = new GameShutdown(lifetime, TimeProvider.System, NullLogger<GameShutdown>.Instance);

        shutdown.Schedule(3600, restart: false);
        shutdown.Schedule(5, restart: true);

        shutdown.Seconds.Should().Be(5);
        shutdown.IsScheduled.Should().BeTrue();
        shutdown.Abort();
    }

    [Fact]
    public async Task A_zero_delay_stops_the_host()
    {
        using var lifetime = new FakeHostLifetime();
        var shutdown = new GameShutdown(lifetime, TimeProvider.System, NullLogger<GameShutdown>.Instance);

        shutdown.Schedule(0, restart: false);

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (lifetime.StopsRequested == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        lifetime.StopsRequested.Should().Be(1);
        shutdown.IsScheduled.Should().BeFalse();
    }
}
