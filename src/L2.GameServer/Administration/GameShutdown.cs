#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/Shutdown.java (the schedule, the abort and the stop of the host) and
// dist/game/data/scripts/handlers/chat/commands/admin/AdminShutdown.java (the commands that set them) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Administration;

/// <summary>
/// The scheduled stop of the host: <c>//server_shutdown seconds</c> and <c>//server_restart seconds</c> ask it to stop after the delay, and
/// <c>//server_abort</c> cancels the stop. The host then shuts its hosted services down in the registered order, which closes the client listener and saves
/// every character that is in the world, as an operator's Ctrl+C does.
/// </summary>
/// <remarks>
/// The reference restarts the JVM after the stop. The port can only stop the process; a restart needs the operator or the service manager to launch it again,
/// which the handler tells the administrator. The ordered shutdown coordinator that M13 adds will replace the lifetime stop with its own sequence.
/// </remarks>
public sealed class GameShutdown(IHostApplicationLifetime lifetime, TimeProvider time, ILogger<GameShutdown> logger)
{
    private readonly object _gate = new();
    private CancellationTokenSource? _pending;
    private int _seconds;

    /// <summary>Whether a stop is scheduled and has not run or been cancelled yet.</summary>
    public bool IsScheduled
    {
        get
        {
            lock (_gate)
            {
                return _pending is not null;
            }
        }
    }

    /// <summary>The delay of the scheduled stop, in seconds, or zero when none is scheduled.</summary>
    public int Seconds
    {
        get
        {
            lock (_gate)
            {
                return _pending is null ? 0 : _seconds;
            }
        }
    }

    /// <summary>Schedules a stop, replacing a stop that is already scheduled.</summary>
    /// <returns>A line for the administrator that says what was scheduled.</returns>
    public string Schedule(int seconds, bool restart)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);
        CancellationTokenSource source;
        lock (_gate)
        {
            _pending?.Cancel();
            _pending?.Dispose();
            source = new CancellationTokenSource();
            _pending = source;
            _seconds = seconds;
        }

        _ = StopAfterAsync(seconds, restart, source);
        logger.LogInformation("A server {Action} is scheduled in {Seconds} seconds.", restart ? "restart" : "shutdown", seconds);
        return restart
            ? $"The server stops in {seconds} seconds; launch the process again to restart it."
            : $"The server shuts down in {seconds} seconds.";
    }

    /// <summary>Cancels the scheduled stop, when one is scheduled.</summary>
    /// <returns>A line for the administrator.</returns>
    public string Abort()
    {
        lock (_gate)
        {
            if (_pending is null)
            {
                return "No shutdown or restart is scheduled.";
            }

            _pending.Cancel();
            _pending.Dispose();
            _pending = null;
            _seconds = 0;
        }

        logger.LogInformation("The scheduled server stop was aborted.");
        return "The scheduled shutdown or restart was aborted.";
    }

    private async Task StopAfterAsync(int seconds, bool restart, CancellationTokenSource source)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds), time, source.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        lock (_gate)
        {
            if (!ReferenceEquals(_pending, source))
            {
                return;
            }

            _pending = null;
            _seconds = 0;
        }

        source.Dispose();
        logger.LogInformation("The scheduled server {Action} runs now; the host is stopping.", restart ? "restart" : "shutdown");
        lifetime.StopApplication();
    }
}
