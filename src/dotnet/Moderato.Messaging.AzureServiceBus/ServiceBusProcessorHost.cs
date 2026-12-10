using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// Runs one session processor per subscription of the host's registry (opt-in: provisions the topology first). Stopping lets the
/// handlers in flight finish; the host's shutdown timeout cancels them (their messages are then redelivered).
/// </summary>
internal sealed partial class ServiceBusProcessorHost(
    ServiceBusConnection connection,
    ServiceBusTopology topology,
    IMessagePump pump,
    IOptions<AzureServiceBusOptions> options,
    TimeProvider time,
    ServiceBusMetrics metrics,
    ILoggerFactory loggers) : IHostedService, IAsyncDisposable
{
    private readonly List<ServiceBusSessionProcessor> _processors = [];
    private readonly CancellationTokenSource _abort = new();
    private readonly ILogger _logger = loggers.CreateLogger<ServiceBusProcessorHost>();

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var client = connection.Client;
        if (settings.IsProvisioningEnabled)
        {
            var provisioner = new ServiceBusTopologyProvisioner(connection.CreateAdministrationClient(), _logger);
            await provisioner.ApplyAsync(topology, cancellationToken).ConfigureAwait(false);
        }

        var retry = new ConsumerRetry(settings.RetryBaseDelay, settings.RetryMaxDelay, topology.Settings.MaxDeliveryCount);
        var consumerLogger = loggers.CreateLogger<SubscriptionConsumer>();
        foreach (var subscription in topology.Subscriptions)
        {
            var consumer = new SubscriptionConsumer(subscription, pump, retry, time, metrics, consumerLogger);
            var processor = client.CreateSessionProcessor(subscription.Topic, subscription.Name, new ServiceBusSessionProcessorOptions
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
            processor.ProcessMessageAsync += args => consumer.ConsumeAsync(args.Message, new SessionSettlement(args), args.CancellationToken, _abort.Token);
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
        using var abortOnTimeout = cancellationToken.Register(_abort.Cancel);
        await Task.WhenAll(_processors.Select(processor => processor.StopProcessingAsync(CancellationToken.None))).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var processor in _processors)
        {
            await processor.DisposeAsync().ConfigureAwait(false);
        }

        _processors.Clear();
        _abort.Dispose();
    }

    [LoggerMessage(1, LogLevel.Information, "Started {Count} Service Bus session processors")]
    private partial void LogStarted(int count);

    [LoggerMessage(2, LogLevel.Error, "Service Bus processor of subscription {Subscription} failed ({ErrorSource}); it keeps running")]
    private partial void LogProcessorError(Exception exception, string subscription, ServiceBusErrorSource errorSource);

    private sealed class SessionSettlement(ProcessSessionMessageEventArgs args) : IMessageSettlement
    {
        public Task CompleteAsync(CancellationToken cancellationToken) => args.CompleteMessageAsync(args.Message, cancellationToken);

        public Task DeadLetterAsync(string reason, string description, CancellationToken cancellationToken) =>
            args.DeadLetterMessageAsync(args.Message, reason, description, cancellationToken);

        public Task AbandonAsync(CancellationToken cancellationToken) => args.AbandonMessageAsync(args.Message, propertiesToModify: null, cancellationToken);

        public void ReleaseSession() => args.ReleaseSession();
    }
}
