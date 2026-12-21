namespace Moderato.Messaging;

/// <summary>
/// Telemetry names of messaging. Add <see cref="ActivitySourceName"/> to the OpenTelemetry tracer and
/// <see cref="MeterName"/> to the meter provider; alert on <see cref="BacklogInstrument"/>,
/// <see cref="OldestAgeInstrument"/> and <see cref="DeadLettersInstrument"/>.
/// </summary>
public static class MessagingTelemetry
{
    /// <summary>The activity source of publish and consume activities.</summary>
    public const string ActivitySourceName = "Moderato.Messaging";

    /// <summary>The meter of the relay and pump instruments.</summary>
    public const string MeterName = "Moderato.Messaging";

    /// <summary>
    /// Producer activity around <c>IOutbox.Publish</c>; its ID is the <c>traceparent</c> stored with the message.
    /// </summary>
    public const string PublishActivityName = "message.publish";

    /// <summary>Consumer activity around a handler; child of the publish activity (via the restored context).</summary>
    public const string ConsumeActivityName = "message.consume";

    /// <summary>Counter: messages the transport confirmed (tag <see cref="ModuleTag"/>).</summary>
    public const string PublishedInstrument = "moderato.messaging.outbox.published";

    /// <summary>Counter: failed send attempts that will be retried (tag <see cref="ModuleTag"/>).</summary>
    public const string FailedInstrument = "moderato.messaging.outbox.failed";

    /// <summary>Counter: messages dead-lettered (tag <see cref="ModuleTag"/>).</summary>
    public const string DeadLetteredInstrument = "moderato.messaging.outbox.dead_lettered";

    /// <summary>Gauge: pending messages per module (the outbox-backlog alert).</summary>
    public const string BacklogInstrument = "moderato.messaging.outbox.backlog";

    /// <summary>Gauge: age in seconds of the oldest pending message per module.</summary>
    public const string OldestAgeInstrument = "moderato.messaging.outbox.oldest_age";

    /// <summary>Gauge: dead-lettered messages per module, waiting for an operator.</summary>
    public const string DeadLettersInstrument = "moderato.messaging.outbox.dead_letters";

    /// <summary>
    /// Counter: deliveries to a subscription (tags <see cref="ModuleTag"/>, <see cref="SubscriptionTag"/>,
    /// <see cref="OutcomeTag"/>).
    /// </summary>
    public const string DeliveriesInstrument = "moderato.messaging.consumer.deliveries";

    /// <summary>Counter: handler runs repeated after <c>MessageOutcome.Retry</c>.</summary>
    public const string HandlerRetriesInstrument = "moderato.messaging.consumer.retries";

    /// <summary>Tag: the module.</summary>
    public const string ModuleTag = "moderato.module";

    /// <summary>Tag: the subscription name.</summary>
    public const string SubscriptionTag = "moderato.subscription";

    /// <summary>Tag: <c>handled</c>, <c>duplicate</c>, <c>rejected</c>, <c>no_handler</c> or <c>failed</c>.</summary>
    public const string OutcomeTag = "moderato.outcome";
}
