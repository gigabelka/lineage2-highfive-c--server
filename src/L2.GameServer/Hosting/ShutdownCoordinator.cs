#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/Shutdown.java (startShutdownActions: the bridge stops first, then the players are
// disconnected and saved, while the scheduler and the database are still up) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Hosting;

/// <summary>One step of the ordered stop, with the name the shutdown report logs.</summary>
/// <param name="Name">The step, such as <c>bridge</c>.</param>
/// <param name="StopAsync">The work of the step.</param>
public sealed record ShutdownPhase(string Name, Func<CancellationToken, Task> StopAsync);

/// <summary>
/// Stops the game half in the reference's order: the bridge first, so no trainer call races the save; then the client connections, which are
/// disconnected and saved; and only then the rest of the hosted services, in the reverse of their registration order. The host registers this
/// coordinator last, so its <see cref="StopAsync"/> runs before any other hosted service stops, while the scheduler and the database are still up.
/// </summary>
/// <remarks>
/// The bridge and the client listener also stop when their own hosted services stop, later in the sequence. Both stops are idempotent, so the second
/// one finds nothing to do. A phase that throws is logged and the next phase still runs: a broken bridge must not stop the characters from being saved.
/// </remarks>
public sealed class ShutdownCoordinator(IReadOnlyList<ShutdownPhase> phases, ILogger<ShutdownCoordinator> logger) : IHostedService
{
    private int _ran;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _ran, 1) != 0)
        {
            return;
        }

        var watch = Stopwatch.StartNew();
        logger.LogInformation("Shutdown: {Count} ordered phases begin.", phases.Count);
        foreach (var phase in phases)
        {
            var started = watch.Elapsed;
            try
            {
                await phase.StopAsync(cancellationToken).ConfigureAwait(false);
                logger.LogInformation(
                    "Shutdown: {Phase} finished in {Millis:F0} ms.",
                    phase.Name,
                    (watch.Elapsed - started).TotalMilliseconds);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Shutdown: {Phase} failed; the next phase runs.", phase.Name);
            }
        }

        logger.LogInformation(
            "Shutdown: ordered phases finished in {Millis:F0} ms; the host stops the remaining services, then the database.",
            watch.Elapsed.TotalMilliseconds);
    }
}
