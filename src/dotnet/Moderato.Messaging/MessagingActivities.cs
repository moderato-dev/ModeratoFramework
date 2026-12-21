using System.Diagnostics;
using System.Globalization;
using Moderato.Context;

namespace Moderato.Messaging;

/// <summary>Starts the publish and consume activities (OpenTelemetry messaging conventions).</summary>
internal static class MessagingActivities
{
    private static readonly ActivitySource Source = new(MessagingTelemetry.ActivitySourceName);

    public static Activity? StartPublish(string module, string messageType, Guid messageId)
    {
        var activity = Source.StartActivity(MessagingTelemetry.PublishActivityName, ActivityKind.Producer);
        activity?.SetTag("messaging.system", "moderato")
            .SetTag("messaging.operation.type", "send")
            .SetTag("messaging.destination.name", messageType)
            .SetTag("messaging.message.id", messageId.ToString())
            .SetTag(MessagingTelemetry.ModuleTag, module);
        return activity;
    }

    /// <summary>
    /// Child of the current activity (the context restore of <c>Moderato.Context</c>), or, when nothing restored one
    /// (no listener on that source), of the <c>traceparent</c> in the headers: the trace continues either way.
    /// </summary>
    public static Activity? StartConsume(SubscriptionEntry subscription, MessageEnvelope envelope, int deliveryCount)
    {
        var parent = default(ActivityContext);
        if (Activity.Current is null
            && envelope.Headers.TryGetValue(ContextHeaders.TraceParent, out var traceParent)
            && ActivityContext.TryParse(
                traceParent,
                envelope.Headers.GetValueOrDefault(ContextHeaders.TraceState),
                isRemote: true,
                out var remote))
        {
            parent = remote;
        }

        var activity = Source.StartActivity(MessagingTelemetry.ConsumeActivityName, ActivityKind.Consumer, parent);
        activity?.SetTag("messaging.system", "moderato")
            .SetTag("messaging.operation.type", "process")
            .SetTag("messaging.destination.name", envelope.Type)
            .SetTag("messaging.consumer.group.name", subscription.Descriptor.Name)
            .SetTag("messaging.message.id", envelope.MessageId.ToString())
            .SetTag("messaging.message.delivery_count", deliveryCount.ToString(CultureInfo.InvariantCulture))
            .SetTag(MessagingTelemetry.ModuleTag, subscription.Descriptor.Module);
        return activity;
    }
}
