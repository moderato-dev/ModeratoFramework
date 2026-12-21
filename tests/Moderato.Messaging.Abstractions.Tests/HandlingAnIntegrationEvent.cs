using Moderato.Contracts;
using Moderato.Domain;
using Moderato.Results;

namespace Moderato.Messaging.Abstractions.Tests;

/// <summary>The handler pattern of the package doc: every business outcome is explicit.</summary>
public sealed class HandlingAnIntegrationEvent
{
    private readonly FakeOrderRepository _repository = new();
    private readonly MarkOrderPaid _handler;

    public HandlingAnIntegrationEvent() => _handler = new MarkOrderPaid(_repository);

    private static MessageContext Context =>
        new(Guid.CreateVersion7(), "payments.payment-succeeded.v1", "payments", DateTimeOffset.UnixEpoch, 1);

    [Fact]
    public async Task Handles_the_event_when_the_save_succeeds()
    {
        _repository.Orders[7] = new Order(7);

        var outcome = await _handler.HandleAsync(
            new PaymentSucceededIntegrationEvent(7),
            Context,
            TestContext.Current.CancellationToken);

        Assert.Equal(MessageOutcomeKind.Handled, outcome.Kind);
        Assert.True(_repository.Orders[7].IsPaid);
    }

    [Fact]
    public async Task Asks_for_a_retry_on_a_concurrency_conflict()
    {
        _repository.Orders[7] = new Order(7);
        _repository.IsConflicting = true;

        var outcome = await _handler.HandleAsync(
            new PaymentSucceededIntegrationEvent(7),
            Context,
            TestContext.Current.CancellationToken);

        Assert.Equal(MessageOutcomeKind.Retry, outcome.Kind);
        Assert.IsType<ConcurrencyConflictError>(outcome.Error);
    }

    [Fact]
    public async Task Rejects_an_event_about_an_unknown_order()
    {
        var outcome = await _handler.HandleAsync(
            new PaymentSucceededIntegrationEvent(7),
            Context,
            TestContext.Current.CancellationToken);

        Assert.Equal(MessageOutcomeKind.Rejected, outcome.Kind);
        Assert.Equal(new OrderNotFoundError(7), outcome.Error);
    }

    private sealed record PaymentSucceededIntegrationEvent(long OrderId) : IIntegrationEvent;

    private sealed record OrderNotFoundError(long OrderId) : DomainError("orders.not-found");

    private sealed class Order(
        long id
    ) : AggregateRoot
    {
        public long Id { get; } = id;

        public bool IsPaid { get; private set; }

        public void MarkPaid() => IsPaid = true;
    }

    private sealed class FakeOrderRepository
    {
        public Dictionary<long, Order> Orders { get; } = [];

        public bool IsConflicting { get; set; }

        public Task<Order?> GetAsync(long orderId, CancellationToken cancellationToken) =>
            Task.FromResult(Orders.GetValueOrDefault(orderId));

        public Task<Result<ConcurrencyConflictError>> SaveAsync(Order order, CancellationToken cancellationToken) =>
            Task.FromResult<Result<ConcurrencyConflictError>>(IsConflicting
                ? new ConcurrencyConflictError()
                : Result.Ok());
    }

    private sealed class MarkOrderPaid(
        FakeOrderRepository repository
    ) : IIntegrationEventHandler<PaymentSucceededIntegrationEvent>
    {
        public async Task<MessageOutcome> HandleAsync(
            PaymentSucceededIntegrationEvent integrationEvent,
            MessageContext context,
            CancellationToken cancellationToken)
        {
            var order = await repository.GetAsync(integrationEvent.OrderId, cancellationToken);
            if (order is null)
                return MessageOutcome.Reject(new OrderNotFoundError(integrationEvent.OrderId));

            order.MarkPaid();
            var saved = await repository.SaveAsync(order, cancellationToken);

            return saved.Match(
                success: () => MessageOutcome.Handled,
                failure: MessageOutcome.Retry   // conflict → reload and run again
            );
        }
    }
}
