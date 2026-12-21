using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// Runs one session processor per subscription of the host's registry (opt-in: provisions the topology first). Stopping
/// lets the handlers in flight finish; the host's shutdown timeout cancels them (their messages are then redelivered).
/// </summary>
internal sealed partial class ServiceBusProcessorHost(
    ServiceBusConnection connection,
    ServiceBusTopology topology,
    IMessagePump pump,
    IOptions<AzureServiceBusOptions> options,
    TimeProvider time,
    ServiceBusMetrics metrics,
    ILoggerFactory loggers
) : IHostedService,
    IAsyncDisposable
{
    private readonly List<ServiceBusSessionProcessor> _processors = [];
    private readonly CancellationTokenSource _abort = new();
    private readonly Lock _gate = new();
    private bool _isDisposed;
    private bool _isAbortReleased;
    private readonly ILogger _logger = loggers.CreateLogger<ServiceBusProcessorHost>();

    /// <summary>
    /// The processors started; zero when <see cref="AzureServiceBusOptions.IsReceivingEnabled"/> is off.
    /// </summary>
    internal int ProcessorCount
    {
        get
        {
            lock (_gate)
            {
                return _processors.Count;
            }
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var client = connection.Client;
        if (settings.IsProvisioningEnabled)
        {
            var provisioner = new ServiceBusTopologyProvisioner(connection.CreateAdministrationClient(), _logger);
            await provisioner.ApplyAsync(topology, cancellationToken).ConfigureAwait(false);
        }

        if (!settings.IsReceivingEnabled)
        {
            LogReceivingDisabled(topology.Subscriptions.Count);
            return;
        }

        var retry = new ConsumerRetry(
            settings.RetryBaseDelay,
            settings.RetryMaxDelay,
            topology.Settings.MaxDeliveryCount);
        var consumerLogger = loggers.CreateLogger<SubscriptionConsumer>();
        foreach (var subscription in topology.Subscriptions)
        {
            var consumer = new SubscriptionConsumer(subscription, pump, retry, time, metrics, consumerLogger);
            var processor = client.CreateSessionProcessor(
                subscription.Topic,
                subscription.Name,
                new ServiceBusSessionProcessorOptions
                {
                    AutoCompleteMessages = false,
                    ReceiveMode = ServiceBusReceiveMode.PeekLock,
                    MaxConcurrentSessions = settings.MaxConcurrentSessions,
                    MaxConcurrentCallsPerSession = 1,
                    PrefetchCount = settings.PrefetchCount,
                    SessionIdleTimeout = settings.SessionIdleTimeout,
                    MaxAutoLockRenewalDuration = settings.MaxAutoLockRenewalDuration,
                    Identifier = subscription.Subscription,
                });
            processor.ProcessMessageAsync += args => consumer.ConsumeAsync(
                args.Message,
                new SessionSettlement(args),
                args.CancellationToken,
                _abort.Token);
            processor.ProcessErrorAsync += args =>
            {
                LogProcessorError(args.Exception, subscription.Subscription, args.ErrorSource);
                return Task.CompletedTask;
            };
            _processors.Add(processor);
        }

        foreach (var processor in _processors)
        {
            await processor.StartProcessingAsync(cancellationToken).ConfigureAwait(false);
        }

        LogStarted(_processors.Count);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        // The processors wait for their handlers; the shutdown timeout cancels those handlers.
        // Idempotent: stopping again, concurrently or after DisposeAsync (a test host stopped twice) is a no-op.
        ServiceBusSessionProcessor[] processors;
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            processors = [.. _processors];
        }

        using var abortOnTimeout = cancellationToken.Register(
            static state => ((ServiceBusProcessorHost)state!).Abort(),
            this);
        await Task.WhenAll(
            processors.Select(
                processor => processor.StopProcessingAsync(CancellationToken.None))).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        ServiceBusSessionProcessor[] processors;
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            processors = [.. _processors];
            _processors.Clear();
        }

        foreach (var processor in processors)
        {
            await processor.DisposeAsync().ConfigureAwait(false);
        }

        // After the processors: their handlers read (and a late stop timeout cancels) the abort token until they are
        // gone.
        lock (_gate)
        {
            _isAbortReleased = true;
            _abort.Dispose();
        }
    }

    private void Abort()
    {
        lock (_gate)
        {
            if (!_isAbortReleased)
            {
                _abort.Cancel();
            }
        }
    }

    [LoggerMessage(1, LogLevel.Information, "Started {Count} Service Bus session processors")]
    private partial void LogStarted(int count);

    [LoggerMessage(
        3,
        LogLevel.Information,
        "Service Bus receiving is off: this host only sends; another host handles the {Count} subscriptions")]
    private partial void LogReceivingDisabled(int count);

    [LoggerMessage(
        2,
        LogLevel.Error,
        "Service Bus processor of subscription {Subscription} failed ({ErrorSource}); it keeps running")]
    private partial void LogProcessorError(Exception exception, string subscription, ServiceBusErrorSource errorSource);

    private sealed class SessionSettlement(
        ProcessSessionMessageEventArgs args
    ) : IMessageSettlement
    {
        public Task CompleteAsync(CancellationToken cancellationToken) =>
            args.CompleteMessageAsync(args.Message, cancellationToken);

        public Task DeadLetterAsync(string reason, string description, CancellationToken cancellationToken) =>
            args.DeadLetterMessageAsync(args.Message, reason, description, cancellationToken);

        public Task AbandonAsync(CancellationToken cancellationToken) =>
            args.AbandonMessageAsync(args.Message, propertiesToModify: null, cancellationToken);

        public void ReleaseSession() => args.ReleaseSession();
    }
}
