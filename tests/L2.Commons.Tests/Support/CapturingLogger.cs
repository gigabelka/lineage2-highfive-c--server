using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace L2.Commons.Tests.Support;

/// <summary>Keeps every log entry so a test can assert on warnings.</summary>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

    public IReadOnlyCollection<string> Warnings =>
        Entries.Where(entry => entry.Level >= LogLevel.Warning).Select(entry => entry.Message).ToArray();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Enqueue((logLevel, formatter(state, exception)));
}
