using Hangfire.Logging;
using Microsoft.Extensions.Logging;
using HangfireLogLevel = Hangfire.Logging.LogLevel;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// Hangfire's logging is process-wide (a static provider, loggers bound when created). This provider forwards every
/// Hangfire log to the logger factory of the most recently started host that is still running, so stopped or disposed
/// hosts (tests, <c>WebApplicationFactory</c>) never receive logs and several hosts in one process do not break each
/// other.
/// </summary>
internal sealed class HangfireLogForwarder : ILogProvider
{
    public static readonly HangfireLogForwarder Instance = new();

    private readonly Lock _gate = new();
    private readonly List<ILoggerFactory> _factories = [];

    private HangfireLogForwarder()
    {
    }

    /// <summary>Forwards Hangfire's logs to <paramref name="factory"/> until the returned handle is disposed.</summary>
    public IDisposable Attach(ILoggerFactory factory)
    {
        lock (_gate)
        {
            _factories.Add(factory);
        }

        LogProvider.SetCurrentLogProvider(this);
        return new Attachment(this, factory);
    }

    public ILog GetLogger(string name) => new ForwardingLog(this, name);

    private ILoggerFactory? Current
    {
        get
        {
            lock (_gate)
            {
                return _factories.Count == 0 ? null : _factories[^1];
            }
        }
    }

    private void Detach(ILoggerFactory factory)
    {
        lock (_gate)
        {
            _factories.Remove(factory);
        }
    }

    private static LogLevel Map(HangfireLogLevel level) => level switch
    {
        HangfireLogLevel.Trace => LogLevel.Trace,
        HangfireLogLevel.Debug => LogLevel.Debug,
        HangfireLogLevel.Info => LogLevel.Information,
        HangfireLogLevel.Warn => LogLevel.Warning,
        HangfireLogLevel.Error => LogLevel.Error,
        _ => LogLevel.Critical,
    };

    private sealed class ForwardingLog(
        HangfireLogForwarder forwarder,
        string name
    ) : ILog
    {
        public bool Log(HangfireLogLevel logLevel, Func<string>? messageFunc, Exception? exception = null)
        {
            if (forwarder.Current is not { } factory)
            {
                return false;
            }

            try
            {
                var logger = factory.CreateLogger(name);
                var level = Map(logLevel);
                if (messageFunc is null)
                {
                    return logger.IsEnabled(level);
                }

                if (logger.IsEnabled(level))
                {
                    // Hangfire hands over finished messages at a level known only at run time: nothing to cache.
#pragma warning disable CA1848
                    logger.Log(level, exception, "{HangfireMessage}", messageFunc());
#pragma warning restore CA1848
                }

                return true;
            }
            catch (ObjectDisposedException)
            {
                // The host was disposed between Current and the call: its logs are gone with it.
                return false;
            }
        }
    }

    private sealed class Attachment(
        HangfireLogForwarder forwarder,
        ILoggerFactory factory
    ) : IDisposable
    {
        public void Dispose() => forwarder.Detach(factory);
    }
}
