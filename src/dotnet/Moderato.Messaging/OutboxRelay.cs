using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Context;

namespace Moderato.Messaging;

/// <summary>Moves committed outbox messages to the transport, at least once: lease a batch per module, send, mark sent
/// only after the transport confirmed; a failure is retried with capped exponential backoff and jitter, then
/// dead-lettered. The background service calls it; tests and tools may call <see cref="RelayOnceAsync"/> directly for a
/// deterministic flush.</summary>
public sealed class OutboxRelay
{
    private readonly IServiceProvider _services;
    private readonly MessagingRegistry _registry;
    private readonly IOptionsMonitor<OutboxRelayOptions> _options;
    private readonly TimeProvider _time;
    private readonly MessagingMetrics _metrics;
    private readonly ILogger<OutboxRelay> _logger;
    private readonly Dictionary<string, DateTimeOffset> _backlogRefreshedAt = new(StringComparer.Ordinal);
    private readonly Lock _backlogLock = new();

    internal OutboxRelay(
        IServiceProvider services,
        MessagingRegistry registry,
        IOptionsMonitor<OutboxRelayOptions> options,
        TimeProvider time,
        MessagingMetrics metrics,
        ILogger<OutboxRelay> logger)
    {
        _services = services;
        _registry = registry;
        _options = options;
        _time = time;
        _metrics = metrics;
        _logger = logger;
    }

    /// <summary>Relays one batch per publishing module. A failing module is logged and skipped; the others continue.
    /// Cancellation stops the pass without marking anything: leased messages are sent again after their lease
    /// expires.</summary>
    /// <param name="cancellationToken">Cancels the pass.</param>
    /// <returns>The number of messages leased (sent or failed); 0 when every outbox was empty.</returns>
    public async Task<int> RelayOnceAsync(CancellationToken cancellationToken)
    {
        var relayed = 0;
        foreach (var module in _registry.PublishingModules)
        {
            relayed += await RelayModuleAsync(module, cancellationToken).ConfigureAwait(false);
        }

        return relayed;
    }

    private async Task<int> RelayModuleAsync(string module, CancellationToken cancellationToken)
    {
        var options = _options.CurrentValue;
        var scope = _services.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            try
            {
                var store = scope.ServiceProvider.GetRequiredKeyedService<IOutboxStore>(module);
                var batch = await store.LeaseBatchAsync(
                    options.BatchSize,
                    options.LeaseDuration,
                    cancellationToken).ConfigureAwait(false);
                if (batch.Count > 0)
                {
                    var ready = await PostponeWaitingAsync(
                        module,
                        scope.ServiceProvider,
                        store,
                        batch,
                        cancellationToken).ConfigureAwait(false);
                    if (ready.Count > 0)
                        await SendAsync(module, store, ready, options, cancellationToken).ConfigureAwait(false);
                }

                await RefreshBacklogAsync(module, store, options, cancellationToken).ConfigureAwait(false);
                return batch.Count;
            }
            catch (Exception exception) when (exception is not OperationCanceledException
                || !cancellationToken.IsCancellationRequested)
            {
                _logger.RelayFailed(exception, module);
                return 0;
            }
        }
    }

    private async Task<IReadOnlyList<OutboxMessage>> PostponeWaitingAsync(
        string module,
        IServiceProvider scope,
        IOutboxStore store,
        IReadOnlyList<OutboxMessage> batch,
        CancellationToken cancellationToken)
    {
        var ready = new List<OutboxMessage>(batch.Count);
        var waiting = new List<Guid>();
        foreach (var message in batch)
        {
            if (await scope.AreContextGatesOpenAsync(
                message.Envelope.Headers,
                cancellationToken).ConfigureAwait(false))
            {
                ready.Add(message);
            }
            else
            {
                waiting.Add(message.Envelope.MessageId);
            }
        }

        if (waiting.Count > 0)
        {
            await store.PostponeAsync(
                waiting,
                _time.GetUtcNow() + ContextGates.RecheckDelay,
                cancellationToken).ConfigureAwait(false);
            _logger.Postponed(waiting.Count, module);
        }

        return ready;
    }

    private async Task SendAsync(
        string module,
        IOutboxStore store,
        IReadOnlyList<OutboxMessage> batch,
        OutboxRelayOptions options,
        CancellationToken cancellationToken)
    {
        var failures = await TrySendAsync(module, batch, cancellationToken).ConfigureAwait(false);

        var sent = batch.Where(message => !failures.ContainsKey(message.Envelope.MessageId)).Select(
            message => message.Envelope.MessageId).ToList();
        if (sent.Count > 0)
        {
            await store.MarkSentAsync(sent, cancellationToken).ConfigureAwait(false);
            _metrics.Published(module, sent.Count);
            _logger.Relayed(sent.Count, module);
        }

        var now = _time.GetUtcNow();
        foreach (var message in batch)
        {
            if (!failures.TryGetValue(message.Envelope.MessageId, out var failure))
            {
                continue;
            }

            var attempt = message.FailedAttempts + 1;
            if (failure.IsPermanent || attempt >= options.MaxAttempts)
            {
                await store.MarkFailedAsync(
                    message.Envelope.MessageId,
                    failure.Error,
                    retryAt: null,
                    cancellationToken).ConfigureAwait(false);
                _metrics.DeadLettered(module);
                _logger.MessageDeadLettered(
                    message.Envelope.MessageId,
                    message.Envelope.Type,
                    module,
                    attempt,
                    failure.Error);
            }
            else
            {
                var retryAt = now + RetryBackoff.Delay(attempt, options, Jitter());
                await store.MarkFailedAsync(
                    message.Envelope.MessageId,
                    failure.Error,
                    retryAt,
                    cancellationToken).ConfigureAwait(false);
                _metrics.Failed(module);
                _logger.MessageSendFailed(
                    message.Envelope.MessageId,
                    message.Envelope.Type,
                    module,
                    attempt,
                    retryAt,
                    failure.Error);
            }
        }
    }

    private async Task<Dictionary<Guid, SendFailure>> TrySendAsync(
        string module,
        IReadOnlyList<OutboxMessage> batch,
        CancellationToken cancellationToken)
    {
        try
        {
            var transport = _services.GetService<IMessageTransport>() ?? throw NoTransport();
            var failures = await transport.SendAsync(
                [.. batch.Select(message => message.Envelope)],
                cancellationToken).ConfigureAwait(false);
            var byId = new Dictionary<Guid, SendFailure>();
            foreach (var failure in failures)
            {
                byId.TryAdd(failure.MessageId, failure);
            }

            return byId;
        }
        catch (Exception exception) when (exception is not OperationCanceledException
            || !cancellationToken.IsCancellationRequested)
        {
            _logger.BatchSendFailed(exception, batch.Count, module);
            var error = $"{exception.GetType().Name}: {exception.Message}";
            return batch.ToDictionary(
                message => message.Envelope.MessageId,
                message => new SendFailure(message.Envelope.MessageId, error));
        }
    }

    private async Task RefreshBacklogAsync(
        string module,
        IOutboxStore store,
        OutboxRelayOptions options,
        CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        lock (_backlogLock)
        {
            if (_backlogRefreshedAt.TryGetValue(
                module,
                out var refreshedAt) && now - refreshedAt < options.PollingInterval)
            {
                return;
            }

            _backlogRefreshedAt[module] = now;
        }

        _metrics.Backlog(module, await store.GetBacklogAsync(cancellationToken).ConfigureAwait(false));
    }

    internal static InvalidOperationException NoTransport() =>
        new(
            "No message transport is configured: call exactly one of m.UseInProcess() or m.UseAzureServiceBus(...) in "
            + "AddModeratoMessaging.");

    [SuppressMessage(
        "Security",
        "CA5394:Do not use insecure randomness",
        Justification = "Retry jitter, not security.")]
    private static double Jitter() => Random.Shared.NextDouble();
}
