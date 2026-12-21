using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Context;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>
/// Delivers one message to one subscription: deserialise once, then per run a new scope with the publisher's context,
/// the inbox check, the handler and the inbox record. <see cref="MessageOutcomeKind.Retry"/> runs again in a fresh
/// scope, a bounded number of times.
/// </summary>
internal sealed class MessagePump(
    IServiceScopeFactory scopes,
    MessagingRegistry registry,
    MessageSerializer serializer,
    IOptions<MessagePumpOptions> options,
    MessagingMetrics metrics,
    ILogger<MessagePump> logger
) : IMessagePump
{
    public async Task<DeliveryResult> DeliverAsync(
        string subscription,
        MessageEnvelope envelope,
        int deliveryCount,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        ArgumentNullException.ThrowIfNull(envelope);

        if (!registry.TryGetSubscription(subscription, out var entry) || entry.Descriptor.MessageType != envelope.Type)
        {
            logger.NoHandler(envelope.MessageId, envelope.Type, subscription);
            return DeliveryResult.NoHandler;
        }

        if (Deserialize(entry, envelope) is not { } message)
        {
            return Reject(entry, envelope, $"The body is not a valid {envelope.Type}.");
        }

        var context = new MessageContext(
            envelope.MessageId,
            envelope.Type,
            envelope.Source,
            envelope.OccurredAt,
            deliveryCount);
        var maxAttempts = options.Value.MaxHandlerAttempts;
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                var run = await RunAsync(entry, envelope, message, context, cancellationToken).ConfigureAwait(false);
                if (run.IsDuplicate)
                {
                    logger.Duplicate(envelope.MessageId, subscription);
                    metrics.Delivered(entry.Descriptor, "duplicate");
                    return DeliveryResult.Duplicate;
                }

                switch (run.Outcome.Kind)
                {
                    case MessageOutcomeKind.Handled:
                        metrics.Delivered(entry.Descriptor, "handled");
                        return DeliveryResult.Handled;
                    case MessageOutcomeKind.Rejected:
                        return Reject(entry, envelope, $"{run.Outcome.Error!.Code}: {run.Outcome.Error}");
                    case MessageOutcomeKind.Retry when attempt < maxAttempts:
                        logger.HandlerRetrying(
                            subscription,
                            envelope.MessageId,
                            attempt,
                            maxAttempts,
                            run.Outcome.Error!.Code);
                        metrics.HandlerRetried(entry.Descriptor);
                        break;
                    case MessageOutcomeKind.Retry:
                        throw new MessageHandlingException(
                            $"{subscription} still asked to retry message {envelope.MessageId} after {maxAttempts} "
                            + $"runs ({run.Outcome.Error!.Code}); it is redelivered with backoff.");
                    default:
                        throw new InvalidOperationException(
                            $"{entry.Descriptor.HandlerType.Name} returned no outcome (default(MessageOutcome)); "
                            + "return MessageOutcome.Handled, Retry or Reject.");
                }
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            metrics.Delivered(entry.Descriptor, "failed");
            throw;
        }
    }

    private object? Deserialize(SubscriptionEntry entry, MessageEnvelope envelope)
    {
        try
        {
            return entry.Deserialize(envelope.Body, serializer.Options);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private DeliveryResult Reject(SubscriptionEntry entry, MessageEnvelope envelope, string reason)
    {
        logger.MessageRejected(entry.Descriptor.Name, envelope.MessageId, envelope.Type, reason);
        metrics.Delivered(entry.Descriptor, "rejected");
        return DeliveryResult.Rejected(reason);
    }

    private async Task<(bool IsDuplicate, MessageOutcome Outcome)> RunAsync(
        SubscriptionEntry entry,
        MessageEnvelope envelope,
        object message,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var services = scope.ServiceProvider;
            using var restored = services.GetRequiredService<IContextPropagator>().Restore(envelope.Headers, services);
            using var activity = MessagingActivities.StartConsume(entry, envelope, context.DeliveryCount);
            try
            {
                var inbox = services.GetRequiredKeyedService<IInboxStore>(entry.Descriptor.Module);
                if (!await inbox.TryBeginAsync(
                    entry.Descriptor.Name,
                    envelope.MessageId,
                    cancellationToken).ConfigureAwait(false))
                {
                    return (true, MessageOutcome.Handled);
                }

                var outcome = await entry.InvokeAsync(services, message, context, cancellationToken).ConfigureAwait(
                    false);
                if (outcome.Kind == MessageOutcomeKind.Handled)
                {
                    await inbox.CompleteAsync(
                        entry.Descriptor.Name,
                        envelope.MessageId,
                        cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    activity?.SetStatus(ActivityStatusCode.Error, outcome.ToString());
                }

                return (false, outcome);
            }
            catch (Exception exception)
            {
                activity?.AddException(exception).SetStatus(ActivityStatusCode.Error, exception.Message);
                throw;
            }
        }
    }
}
