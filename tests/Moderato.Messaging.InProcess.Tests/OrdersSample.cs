using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Domain;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.Contract;

namespace Moderato.Messaging.InProcess.Tests;

/// <summary>Domain event of the orders module.</summary>
public sealed record OrderPaid(long OrderId, decimal Amount) : IDomainEvent;

/// <summary>Integration event of the orders module.</summary>
public sealed record OrderPaidIntegrationEvent(
    long OrderId,
    decimal Amount) : IIntegrationEvent<OrderPaidIntegrationEvent>
{
    public static string MessageType => "orders.order-paid.v1";
}

/// <summary>An aggregate that raises the domain event.</summary>
public sealed class Order(
    long id
) : AggregateRoot
{
    public long Id { get; } = id;

    public void Pay(decimal amount) => Raise(new OrderPaid(Id, amount));
}

/// <summary>Orders.Application: translates the domain event into the integration event.</summary>
public sealed class PublishOrderPaid : IDomainEventHandler<OrderPaid>
{
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        outbox.Publish(
            new OrderPaidIntegrationEvent(domainEvent.OrderId, domainEvent.Amount),
            domainEvent.OrderId.ToString(CultureInfo.InvariantCulture));
        return ValueTask.CompletedTask;
    }
}

/// <summary>Orders.Infrastructure.Database: dispatches the domain events before the one SaveChanges.</summary>
public sealed class OrderRepository(
    [FromKeyedServices("orders")] IOutbox outbox,
    IDomainEventDispatcher dispatcher
)
{
    public async Task SaveAsync(Order order, CancellationToken cancellationToken)
    {
        await dispatcher.DispatchAsync(order.DequeueEvents(), outbox, cancellationToken);
        // await db.SaveChangesAsync(cancellationToken);   // aggregate + outbox rows in one transaction
    }
}

/// <summary>Shipping reacts to paid orders.</summary>
public sealed class ShipOrder(
    ContractProbe probe,
    IServiceProvider scope
) : IIntegrationEventHandler<OrderPaidIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        OrderPaidIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        probe.HandleAsync("shipping", integrationEvent, context, scope);
}

/// <summary>Invoicing reacts to paid orders.</summary>
public sealed class InvoiceOrder(
    ContractProbe probe,
    IServiceProvider scope
) : IIntegrationEventHandler<OrderPaidIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        OrderPaidIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        probe.HandleAsync("invoicing", integrationEvent, context, scope);
}
