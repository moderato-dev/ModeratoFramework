using System.Collections.Concurrent;
using Catalog.Application.Contracts.Performances;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Catalog.IntegrationTests.Fixtures;

/// <summary>What the probe subscriber received, in order of delivery.</summary>
public sealed class CatalogEventsProbe
{
    private readonly ConcurrentQueue<(IIntegrationEvent Event, MessageContext Context, string? TenantId)> _received =
        new();

    /// <summary>Every delivery handled.</summary>
    public IReadOnlyList<(IIntegrationEvent Event, MessageContext Context, string? TenantId)> Received =>
        [.. _received];

    /// <summary>The deliveries of <typeparamref name="TEvent"/>.</summary>
    /// <typeparam name="TEvent">The event type.</typeparam>
    /// <returns>The events.</returns>
    public IReadOnlyList<TEvent> Of<TEvent>() => [.. _received.Select(r => r.Event).OfType<TEvent>()];

    internal void Record(IIntegrationEvent integrationEvent, MessageContext context, string? tenantId) =>
        _received.Enqueue((integrationEvent, context, tenantId));
}

/// <summary>A subscriber in another module would look like this: it records and is done.</summary>
/// <param name="probe">The recorder.</param>
/// <param name="tenant">The tenant the delivery runs in (from the message headers).</param>
public sealed class CatalogEventsProbeHandler(
    CatalogEventsProbe probe,
    ITenantContext tenant
) : IIntegrationEventHandler<PerformancePutOnSaleIntegrationEvent>,
    IIntegrationEventHandler<PerformanceCancelledIntegrationEvent>,
    IIntegrationEventHandler<PerformanceCompletedIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        PerformancePutOnSaleIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        Record(integrationEvent, context);

    public Task<MessageOutcome> HandleAsync(
        PerformanceCancelledIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        Record(integrationEvent, context);

    public Task<MessageOutcome> HandleAsync(
        PerformanceCompletedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        Record(integrationEvent, context);

    private Task<MessageOutcome> Record(IIntegrationEvent integrationEvent, MessageContext context)
    {
        probe.Record(integrationEvent, context, tenant.TenantId?.Value);
        return Task.FromResult(MessageOutcome.Handled);
    }
}
