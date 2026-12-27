using System.Collections.Concurrent;
using Catalog.Application.Contracts.Performances.Events;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Catalog.IntegrationTests.Fixtures;

public sealed class CatalogEventsProbe
{
    private readonly ConcurrentQueue<(IIntegrationEvent Event, MessageContext Context, string? TenantId)> _received =
        new();

    public IReadOnlyList<(IIntegrationEvent Event, MessageContext Context, string? TenantId)> Received =>
        [.. _received];

    public IReadOnlyList<TEvent> Of<TEvent>() => [.. _received.Select(r => r.Event).OfType<TEvent>()];

    internal void Record(IIntegrationEvent integrationEvent, MessageContext context, string? tenantId) =>
        _received.Enqueue((integrationEvent, context, tenantId));
}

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
        probe.Record(integrationEvent, context, tenant.TenantId?.ToString());
        return Task.FromResult(MessageOutcome.Handled);
    }
}
