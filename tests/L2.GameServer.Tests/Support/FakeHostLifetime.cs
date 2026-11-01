using Microsoft.Extensions.Hosting;

namespace L2.GameServer.Tests.Support;

/// <summary>A host lifetime that records a requested stop instead of ending the test process.</summary>
internal sealed class FakeHostLifetime : IHostApplicationLifetime, IDisposable
{
    private readonly CancellationTokenSource _started = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly CancellationTokenSource _stopped = new();

    public CancellationToken ApplicationStarted => _started.Token;

    public CancellationToken ApplicationStopping => _stopping.Token;

    public CancellationToken ApplicationStopped => _stopped.Token;

    public int StopsRequested { get; private set; }

    public void StopApplication() => StopsRequested++;

    public void Start() => _started.Cancel();

    public void Dispose()
    {
        _started.Dispose();
        _stopping.Dispose();
        _stopped.Dispose();
    }
}
