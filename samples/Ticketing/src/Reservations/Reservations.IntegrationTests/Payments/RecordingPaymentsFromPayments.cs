using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;
using Moderato.Results;
using Moderato.Testing.Integration;
using Moderato.Testing;
using Reservations.Application.Contracts.DiscountCodes.Queries;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Orders;
using Reservations.Domain.Shared.Orders.Errors;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Payments;

[Trait("Category", "slow")]
public sealed class RecordingPaymentsFromPayments(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<MessageOutcome> PaidAsync(OrderId orderId, Guid paymentId, int amountInCents)
    {
        await using var scope = api.TenantScope();
        return await scope.ServiceProvider.GetRequiredService<MarkOrderPaid>()
            .HandleAsync(new SucceededPayment(orderId, paymentId, amountInCents), Cancellation);
    }

    private async Task<MessageOutcome> FailedAsync(OrderId orderId)
    {
        await using var scope = api.TenantScope();
        return await scope.ServiceProvider.GetRequiredService<CancelOrderAfterFailedPayment>()
            .HandleAsync(new FailedPayment(orderId, Guid.CreateVersion7(), "card-declined"), Cancellation);
    }

    [Fact]
    public async Task A_payment_for_an_order_awaiting_it_marks_it_paid_sells_its_seats_and_redeems_its_code()
    {
        var performanceId = await api.OnSaleAsync();
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("PAID"), percentage: 20);
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1", "S2");
        using var applied = await customer.ApplyCodeAsync(placed.OrderId, code.Code);
        await customer.CheckedOutAsync(placed.OrderId);

        var outcome = await PaidAsync(placed.OrderId, Guid.CreateVersion7(), 4000);
        await api.RelayAsync(Cancellation);
        await api.RelayAsync(Cancellation);

        Assert.Equal(MessageOutcomeKind.Handled, outcome.Kind);
        Assert.Equal(OrderState.Paid, (await customer.GetOrderAsync(placed.OrderId)).State);
        var seatMap = await customer.GetSeatMapAsync(performanceId);
        Assert.Equal((SeatState.Sold, SeatState.Sold), (seatMap.StateOf("S1"), seatMap.StateOf("S2")));
        using var marketing = api.Marketing();
        using var codes = await marketing.QueryAsync(
            "/api/reservations/discount-codes",
            new FindDiscountCodesQuery { CodeStartsWith = code.Code });
        Assert.Equal(1, Assert.Single((await codes.ReadAsync<PagedResult<DiscountCodeListItem>>()).Items).Redemptions);
    }

    [Fact]
    public async Task The_same_payment_twice_is_recorded_once()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S3");
        await customer.CheckedOutAsync(placed.OrderId);
        var paymentId = Guid.CreateVersion7();

        var first = await PaidAsync(placed.OrderId, paymentId, 2500);
        var second = await PaidAsync(placed.OrderId, paymentId, 2500);

        Assert.Equal((MessageOutcomeKind.Handled, MessageOutcomeKind.Handled), (first.Kind, second.Kind));
        Assert.Single(
            await ReservationsTables.ReadOutboxAsync(api.Database.ConnectionString, placed.OrderId.ToString()),
            row => row.Type == OrderPaidIntegrationEvent.MessageType);
    }

    [Fact]
    public async Task A_payment_after_the_hold_lapsed_expires_the_order_and_is_rejected_for_a_refund()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S4");
        await customer.CheckedOutAsync(placed.OrderId);
        api.Time.Advance(TimeSpan.FromMinutes(16));
        var paymentId = Guid.CreateVersion7();

        var outcome = await PaidAsync(placed.OrderId, paymentId, 2500);

        Assert.Equal(MessageOutcomeKind.Handled, outcome.Kind);
        Assert.Equal(OrderState.Expired, (await customer.GetOrderAsync(placed.OrderId)).State);
        var rejected = Assert.Single(
            await ReservationsTables.ReadOutboxAsync(api.Database.ConnectionString, placed.OrderId.ToString()),
            row => row.Type == OrderPaymentRejectedIntegrationEvent.MessageType);
        Assert.Equal((paymentId, 2500, "OrderExpired"), (
            rejected.BodyJson.GetProperty("paymentId").GetGuid(),
            rejected.BodyJson.GetProperty("amountInCents").GetInt32(),
            rejected.BodyJson.GetProperty("reason").GetString()));
    }

    [Fact]
    public async Task A_payment_for_a_cancelled_order_is_rejected_for_a_refund()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S5");
        await customer.CheckedOutAsync(placed.OrderId);
        using var cancelled = await customer.SendAsync(
            HttpMethod.Post,
            $"/api/reservations/orders/{placed.OrderId}/cancel");

        var outcome = await PaidAsync(placed.OrderId, Guid.CreateVersion7(), 2500);

        Assert.Equal(OrderState.Cancelled, (await customer.GetOrderAsync(placed.OrderId)).State);
        var rejected = Assert.Single(
            await ReservationsTables.ReadOutboxAsync(api.Database.ConnectionString, placed.OrderId.ToString()),
            row => row.Type == OrderPaymentRejectedIntegrationEvent.MessageType);
        Assert.Equal(
            (MessageOutcomeKind.Handled, "OrderCancelled"),
            (outcome.Kind, rejected.BodyJson.GetProperty("reason").GetString()));
    }

    [Fact]
    public async Task A_failed_payment_cancels_the_order_and_releases_its_seats()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S6");
        await customer.CheckedOutAsync(placed.OrderId);

        var outcome = await FailedAsync(placed.OrderId);
        await api.RelayAsync(Cancellation);

        Assert.Equal(MessageOutcomeKind.Handled, outcome.Kind);
        var order = await customer.GetOrderAsync(placed.OrderId);
        Assert.Equal((OrderState.Cancelled, CancellationReason.PaymentFailed), (order.State, order.CancellationReason));
        Assert.Equal(SeatState.Free, (await customer.GetSeatMapAsync(performanceId)).StateOf("S6"));
    }

    [Fact]
    public async Task A_payment_for_an_unknown_order_is_rejected_to_the_dead_letters()
    {
        var paid = await PaidAsync(OrderId.New(api.Time), Guid.CreateVersion7(), 2500);
        var failed = await FailedAsync(OrderId.New(api.Time));

        Assert.Equal((MessageOutcomeKind.Rejected, MessageOutcomeKind.Rejected), (paid.Kind, failed.Kind));
    }

    [Fact]
    public async Task Payments_reads_what_to_pay_for_an_order_and_another_tenants_order_does_not_exist()
    {
        var performanceId = await api.OnSaleAsync();
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S7");
        await customer.CheckedOutAsync(placed.OrderId);

        await using var acme = api.TenantScope();
        var payable = await PayableAsync(acme, placed.OrderId);
        await using var globex = api.TenantScope(ReservationsApi.Globex);
        var elsewhere = await PayableAsync(globex, placed.OrderId);

        Assert.Equal(
            new PayableOrder(placed.OrderId, 2500, "EUR", OrderState.AwaitingPayment, placed.ExpiresAt, "customer-1"),
            payable.AssertSuccess());
        elsewhere.AssertFailure();
    }

    private static Task<Result<PayableOrder, OrderErrors.NotFound>> PayableAsync(
        AsyncServiceScope scope,
        OrderId orderId) => scope.ServiceProvider
        .GetRequiredService<IQueryHandler<GetPayableOrderQuery, Result<PayableOrder, OrderErrors.NotFound>>>()
        .HandleAsync(new GetPayableOrderQuery(orderId), Cancellation);
}
