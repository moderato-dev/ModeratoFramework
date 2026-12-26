namespace Moderato.Messaging.Abstractions;

/// <summary>Delivery metadata for an <see cref="IIntegrationEventHandler{TEvent}"/>.</summary>
/// <param name="MessageId">The envelope's ID, the same on every delivery.</param>
/// <param name="Type">The wire name of the message.</param>
/// <param name="Source">The publishing module.</param>
/// <param name="OccurredAt">When it was published.</param>
/// <param name="DeliveryCount">1 on the first delivery; higher on a redelivery, as far as the transport knows.</param>
public sealed record MessageContext(
    Guid MessageId,
    string Type,
    string Source,
    DateTimeOffset OccurredAt,
    int DeliveryCount
);
