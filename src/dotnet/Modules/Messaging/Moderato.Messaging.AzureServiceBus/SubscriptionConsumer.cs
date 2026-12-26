using System.Diagnostics;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace Moderato.Messaging.AzureServiceBus;

internal interface IMessageSettlement
{
    Task CompleteAsync(CancellationToken cancellationToken);

    Task DeadLetterAsync(string reason, string description, CancellationToken cancellationToken);

    Task AbandonAsync(CancellationToken cancellationToken);

    void ReleaseSession();
}

// Service Bus redelivers an abandoned message at once: the wait comes before abandoning.
internal sealed record ConsumerRetry(TimeSpan BaseDelay, TimeSpan MaxDelay, int MaxDeliveryCount)
{
    public TimeSpan DelayBeforeAbandon(int deliveryCount)
    {
        if (deliveryCount >= MaxDeliveryCount)
        {
            return TimeSpan.Zero;
        }

        var factor = Math.Pow(2, Math.Max(0, deliveryCount - 1));
        var ticks = Math.Min(MaxDelay.Ticks, BaseDelay.Ticks * factor);
        return TimeSpan.FromTicks((long)ticks);
    }
}

internal sealed partial class SubscriptionConsumer(
    ServiceBusSubscriptionDefinition subscription,
    IMessagePump pump,
    ConsumerRetry retry,
    TimeProvider time,
    ServiceBusMetrics metrics,
    ILogger logger
)
{
    private const int MaxDescriptionLength = 4096;

    public async Task ConsumeAsync(
        ServiceBusReceivedMessage message,
        IMessageSettlement settlement,
        CancellationToken stopping,
        CancellationToken abort)
    {
        if (!ServiceBusEnvelopes.TryRead(message, out var envelope, out var error))
        {
            LogInvalidEnvelope(message.MessageId, subscription.Subscription, error);
            await DeadLetterAsync(settlement, "InvalidEnvelope", error).ConfigureAwait(false);
            return;
        }

        DeliveryResult result;
        try
        {
            result = await DeliverOutsideTheBrokersActivityAsync(envelope, message.DeliveryCount, abort).ConfigureAwait(
                false);
        }
        catch (Exception exception) when (!abort.IsCancellationRequested)
        {
            await AbandonAsync(settlement, envelope, message.DeliveryCount, exception, stopping).ConfigureAwait(false);
            return;
        }

        switch (result.Status)
        {
            case DeliveryStatus.Handled or DeliveryStatus.Duplicate:
                await settlement.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                metrics.Settled(subscription, ServiceBusMetrics.Completed);
                break;
            default:
                await DeadLetterAsync(
                    settlement,
                    result.Status.ToString(),
                    result.Reason ?? result.Status.ToString()).ConfigureAwait(false);
                break;
        }

        if (envelope.PartitionKey is null)
        {
            settlement.ReleaseSession();
        }
    }

    // The SDK's process activity must not become the parent: the consume activity continues the trace of the envelope.
    // Activity.Current is async local: the caller keeps its own.
    private async Task<DeliveryResult> DeliverOutsideTheBrokersActivityAsync(
        MessageEnvelope envelope,
        int deliveryCount,
        CancellationToken cancellationToken)
    {
        Activity.Current = null;
        return await pump.DeliverAsync(
            subscription.Subscription,
            envelope,
            deliveryCount,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task AbandonAsync(
        IMessageSettlement settlement,
        MessageEnvelope envelope,
        int deliveryCount,
        Exception exception,
        CancellationToken stopping)
    {
        var delay = retry.DelayBeforeAbandon(deliveryCount);
        LogDeliveryFailed(exception, envelope.MessageId, subscription.Subscription, deliveryCount, delay);
        try
        {
            await Task.Delay(delay, time, stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Stopping: hand the message back now; the next processor gets it.
        }

        await settlement.AbandonAsync(CancellationToken.None).ConfigureAwait(false);
        metrics.Settled(subscription, ServiceBusMetrics.Abandoned);
    }

    private async Task DeadLetterAsync(IMessageSettlement settlement, string reason, string description)
    {
        var text = description.Length <= MaxDescriptionLength ? description : description[..MaxDescriptionLength];
        await settlement.DeadLetterAsync(reason, text, CancellationToken.None).ConfigureAwait(false);
        metrics.Settled(subscription, ServiceBusMetrics.DeadLettered);
    }

    [LoggerMessage(
        1,
        LogLevel.Error,
        "Message {MessageId} on subscription {Subscription} is not a Moderato envelope; it is dead-lettered: {Error}")]
    private partial void LogInvalidEnvelope(string messageId, string subscription, string error);

    [LoggerMessage(
        2,
        LogLevel.Warning,
        "Subscription {Subscription} failed message {MessageId} (delivery {DeliveryCount}); it is abandoned after "
        + "{Delay} and redelivered")]
    private partial void LogDeliveryFailed(
        Exception exception,
        Guid messageId,
        string subscription,
        int deliveryCount,
        TimeSpan delay);
}
