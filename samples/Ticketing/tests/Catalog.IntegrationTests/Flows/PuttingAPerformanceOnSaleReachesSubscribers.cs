using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;

namespace Catalog.IntegrationTests.Flows;

/// <summary>
/// Put on sale → outbox → relay → a subscriber in another module, in-process (the shape of a Service Bus delivery).
/// </summary>
[Trait("Category", "slow")]
public sealed class PuttingAPerformanceOnSaleReachesSubscribers(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_subscriber_receives_the_seats_with_their_zone_and_the_price_list_in_the_performances_tenant()
    {
        using var manager = api.Manager();
        var (hallId, performanceId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());
        await manager.PutOnSaleAsync(performanceId);

        await api.RelayAsync(Cancellation);

        var (received, _, tenantId) = Assert.Single(
            api.Probe.Received,
            r => r.Event is PerformancePutOnSaleIntegrationEvent e && e.PerformanceId == performanceId);
        var onSale = (PerformancePutOnSaleIntegrationEvent)received;
        Assert.Equal(
            (hallId, "Swan Lake", 8, 8),
            (onSale.HallId, onSale.Title, onSale.Seats.Count, onSale.Prices.Count));
        Assert.Contains(new PerformanceSeat("Balcony", "C", "C2"), onSale.Seats);
        Assert.Contains(new PerformancePrice("Stalls", TicketType.Child, 2500), onSale.Prices);
        Assert.Equal(CatalogApi.Acme, tenantId);
    }

    [Fact]
    public async Task A_message_delivered_twice_is_handled_once()
    {
        using var manager = api.Manager();
        var (_, performanceId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());
        using var cancelled = await manager.SendAsync(
            HttpMethod.Post,
            $"/api/catalog/performances/{performanceId}/cancel");
        var row = Assert.Single(
            await CatalogTables.ReadOutboxAsync(api.Database.ConnectionString, performanceId.ToString()),
            message => message.Type == PerformanceCancelledIntegrationEvent.MessageType);
        var envelope = new MessageEnvelope
        {
            MessageId = row.MessageId,
            Type = row.Type,
            Source = row.Source,
            OccurredAt = row.OccurredAt,
            Body = System.Text.Encoding.UTF8.GetBytes(row.Body),
            Headers = row.HeaderValues.ToDictionary(),
            PartitionKey = row.PartitionKey,
        };
        var pump = api.Factory.Services.GetRequiredService<IMessagePump>();

        var subscription = $"{CatalogApi.ProbeModule}.{PerformanceCancelledIntegrationEvent.MessageType}";

        var first = await pump.DeliverAsync(subscription, envelope, 1, Cancellation);
        var second = await pump.DeliverAsync(subscription, envelope, 2, Cancellation);

        Assert.Equal((DeliveryStatus.Handled, DeliveryStatus.Duplicate), (first.Status, second.Status));
        Assert.Single(api.Probe.Of<PerformanceCancelledIntegrationEvent>(), e => e.PerformanceId == performanceId);
    }
}
