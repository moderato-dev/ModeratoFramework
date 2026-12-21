using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Moderato.ServiceDefaults.Tests;

/// <summary>
/// A logger provider that records what reaches a sink. Its loggers accept buffered records, like a real sink.
/// </summary>
internal sealed class RecordingLogs : ILoggerProvider
{
    private readonly List<(LogLevel Level, string Message)> _records = [];

    public IReadOnlyList<string> Messages
    {
        get
        {
            lock (_records)
                return [.. _records.Select(record => record.Message)];
        }
    }

    public ILogger CreateLogger(string categoryName) => new Sink(this);

    public void Dispose()
    {
    }

    private void Add(LogLevel level, string message)
    {
        lock (_records)
            _records.Add((level, message));
    }

    private sealed class Sink(
        RecordingLogs owner
    ) : ILogger,
        IBufferedLogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            owner.Add(logLevel, formatter(state, exception));

        public void LogRecords(IEnumerable<BufferedLogRecord> records)
        {
            foreach (var record in records)
                owner.Add(record.LogLevel, record.FormattedMessage ?? string.Empty);
        }
    }
}
