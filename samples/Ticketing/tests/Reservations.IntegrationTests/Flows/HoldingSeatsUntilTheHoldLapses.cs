using Catalog.Application.Contracts.Performances;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Flows;

/// <summary>
/// Catalog puts a performance on sale in the same host → Reservations opens its seating → a hold → 15 minutes →
/// expired, seats free.
/// </summary>
[Trait("Category", "slow")]
public sealed class HoldingSeatsUntilTheHoldLapses(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_unpaid_order_expires_after_15_minutes_and_its_seats_are_free_again()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1", "S2");

        await api.RelayAsync(Cancellation);   // order placed → the expiry is scheduled
        await api.Jobs.AdvanceAsync(TimeSpan.FromMinutes(14), api.Time.Advance, Cancellation);
        var beforeExpiry = await customer.GetOrderAsync(placed.OrderId);
        await api.Jobs.AdvanceAsync(TimeSpan.FromMinutes(1), api.Time.Advance, Cancellation);
        await api.RelayAsync(Cancellation);   // order expired → the seats are released

        Assert.Equal(OrderState.Pending, beforeExpiry.State);
        Assert.Equal(OrderState.Expired, (await customer.GetOrderAsync(placed.OrderId)).State);
        var seatMap = await customer.GetSeatMapAsync(performanceId);
        Assert.Equal((SeatState.Free, SeatState.Free), (seatMap.StateOf("S1"), seatMap.StateOf("S2")));
        Assert.Empty(api.Jobs.Dead);
    }

    [Fact]
    public async Task A_paid_order_is_left_alone_when_its_expiry_comes()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S3");
        await customer.CheckedOutAsync(placed.OrderId);
        await api.RelayAsync(Cancellation);
        await using (var scope = api.TenantScope())
        {
            var paid = await scope.ServiceProvider.GetRequiredService<Reservations.Application.Orders.MarkOrderPaid>()
                .HandleAsync(new(placed.OrderId, Guid.CreateVersion7(), placed.TotalInCents), Cancellation);
            Assert.Equal(MessageOutcomeKind.Handled, paid.Kind);
        }

        await api.Jobs.AdvanceAsync(TimeSpan.FromMinutes(16), api.Time.Advance, Cancellation);
        await api.RelayAsync(Cancellation);

        Assert.Equal(OrderState.Paid, (await customer.GetOrderAsync(placed.OrderId)).State);
        Assert.Equal(SeatState.Sold, (await customer.GetSeatMapAsync(performanceId)).StateOf("S3"));
        Assert.Empty(api.Jobs.Dead);
    }

    [Fact]
    public async Task Put_on_sale_delivered_twice_opens_the_seating_once()
    {
        var performanceId = await api.DraftAsync();
        using var programmer = api.Programmer();
        using var onSale = await programmer.SendAsync(
            HttpMethod.Post,
            $"/api/catalog/performances/{performanceId}/put-on-sale");
        var row = Assert.Single(
            await ReservationsTables.ReadOutboxAsync(
                api.Database.ConnectionString,
                performanceId.ToString(),
                schema: "catalog"),
            message => message.Type == PerformancePutOnSaleIntegrationEvent.MessageType);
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
        var subscription = $"{ReservationsNames.Module}.{PerformancePutOnSaleIntegrationEvent.MessageType}";

        var first = await pump.DeliverAsync(subscription, envelope, 1, Cancellation);
        var second = await pump.DeliverAsync(subscription, envelope, 2, Cancellation);

        Assert.Equal((DeliveryStatus.Handled, DeliveryStatus.Duplicate), (first.Status, second.Status));
        using var customer = api.Customer();
        Assert.Equal(8, (await customer.GetSeatMapAsync(performanceId)).Seats.Count);
    }
}
