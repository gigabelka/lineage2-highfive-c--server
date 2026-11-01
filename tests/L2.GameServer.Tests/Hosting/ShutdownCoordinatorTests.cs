using FluentAssertions;
using L2.GameServer.Hosting;
using L2.GameServer.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.GameServer.Tests.Hosting;

/// <summary>
/// The ordered stop: the phases run in the order they were registered, a failing phase does not stop the next one, and a second stop does nothing.
/// </summary>
public sealed class ShutdownCoordinatorTests
{
    [Fact]
    public async Task The_phases_run_in_the_registered_order()
    {
        var calls = new List<string>();
        var coordinator = Coordinator(
            ("bridge", _ => { calls.Add("bridge"); return Task.CompletedTask; }),
            ("clients", _ => { calls.Add("clients"); return Task.CompletedTask; }));

        await coordinator.StopAsync(CancellationToken.None);

        calls.Should().Equal("bridge", "clients");
    }

    [Fact]
    public async Task A_failing_phase_is_logged_and_the_next_phase_still_runs()
    {
        var logger = new RecordingLogger<ShutdownCoordinator>();
        var ran = false;
        var coordinator = new ShutdownCoordinator(
        [
            new ShutdownPhase("bridge", _ => throw new InvalidOperationException("bridge broke")),
            new ShutdownPhase("clients", _ =>
            {
                ran = true;
                return Task.CompletedTask;
            }),
        ],
            logger);

        await coordinator.StopAsync(CancellationToken.None);

        ran.Should().BeTrue();
        logger.Messages.Should().Contain(message => message.Contains("bridge failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_second_stop_runs_nothing()
    {
        var calls = 0;
        var coordinator = Coordinator(("one", _ => { calls++; return Task.CompletedTask; }));

        await coordinator.StopAsync(CancellationToken.None);
        await coordinator.StopAsync(CancellationToken.None);

        calls.Should().Be(1);
    }

    private static ShutdownCoordinator Coordinator(params (string Name, Func<CancellationToken, Task> Stop)[] phases) =>
        new(phases.Select(phase => new ShutdownPhase(phase.Name, phase.Stop)).ToList(), NullLogger<ShutdownCoordinator>.Instance);
}
