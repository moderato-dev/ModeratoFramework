using Microsoft.Extensions.Logging;

namespace Moderato.Jobs.Tests.Fixtures;

/// <summary>Keeps every log entry with its structured state.</summary>
public sealed class LogRecorder : ILoggerProvider
{
    private readonly List<LogEntry> _entries = [];

    public IReadOnlyList<LogEntry> Entries
    {
        get
        {
            lock (_entries)
            {
                return [.. _entries];
            }
        }
    }

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class Logger(
        LogRecorder recorder,
        string category
    ) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var values = state as IReadOnlyList<KeyValuePair<string, object?>> ?? [];
            lock (recorder._entries)
            {
                recorder._entries.Add(
                    new LogEntry(
                        category,
                        logLevel,
                        formatter(state, exception),
                        values.ToDictionary(v => v.Key, v => v.Value),
                        exception));
            }
        }
    }
}

public sealed record LogEntry(
    string Category,
    LogLevel Level,
    string Message,
    Dictionary<string, object?> Values,
    Exception? Exception
);
