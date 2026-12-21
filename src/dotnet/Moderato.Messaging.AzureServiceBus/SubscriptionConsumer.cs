using System.Diagnostics;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>How the received message ends: settled on the broker (seam over the SDK's event args, for tests).</summary>
internal interface IMessageSettlement
{
    Task CompleteAsync(CancellationToken cancellationToken);

    Task DeadLetterAsync(string reason, string description, CancellationToken cancellationToken);

    Task AbandonAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Lets the processor take another session now instead of waiting the idle timeout for more messages of this one.
    /// </summary>
    void ReleaseSession();
}

/// <summary>
/// The wait before a failed message is abandoned: Service Bus redelivers an abandoned message at once.
/// </summary>
/// <param name="BaseDelay">The wait after the first delivery.</param>
/// <param name="MaxDelay">The longest wait.</param>
/// <param name="MaxDeliveryCount">The subscription's max delivery count: the last delivery is abandoned at once (it
/// goes to the DLQ).</param>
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

/// <summary>
/// Delivers each received message of one subscription to <see cref="IMessagePump"/> and settles it: Handled/Duplicate ⇒
/// complete; NoHandler/Rejected/not an envelope ⇒ dead-letter at once with the reason; exception ⇒ abandon after a
/// backoff (the broker's max delivery count then dead-letters it).
/// </summary>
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

    /// <summary>Consumes one message.</summary>
    /// <param name="message">The received message.</param>
    /// <param name="settlement">Settles it.</param>
    /// <param name="stopping">The processor stops: cut a backoff short.</param>
    /// <param name="abort">The host's shutdown timeout elapsed: cancel the handler.</param>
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

    // The SDK's process activity (when its sources are listened to) must not become the parent: the consume activity
    // continues the publisher's trace from the envelope's traceparent. Changing Activity.Current here does not leak to
    // the caller (async local).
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
