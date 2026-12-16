using Moderato.Contracts;
using Moderato.Domain;
using Moderato.Ids;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.Tests.Fixtures;

/// <summary>A strongly typed ID in a message body.</summary>
[StronglyTypedId]
public readonly partial record struct OrderId(long Value);

/// <summary>Domain event of the orders module.</summary>
public sealed record OrderPaid(OrderId OrderId, decimal Amount) : IDomainEvent;

/// <summary>Domain event nobody handles.</summary>
public sealed record OrderViewed(OrderId OrderId) : IDomainEvent;

/// <summary>Integration event published by orders.</summary>
public sealed record OrderPaidIntegrationEvent(OrderId OrderId, decimal Amount) : IIntegrationEvent;

/// <summary>Integration event published by payments, consumed by orders.</summary>
public sealed record PaymentSucceededIntegrationEvent(OrderId OrderId) : IIntegrationEvent;

/// <summary>Not registered anywhere.</summary>
public sealed record UnregisteredIntegrationEvent(int Value) : IIntegrationEvent;

/// <summary>Translates the domain event into the integration event.</summary>
public sealed class PublishOrderPaid(HandlerScript script) : IDomainEventHandler<OrderPaid>
{
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        script.Record(nameof(PublishOrderPaid), domainEvent);
        outbox.Publish(new OrderPaidIntegrationEvent(domainEvent.OrderId, domainEvent.Amount), domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}

/// <summary>A second handler of the same domain event: runs after the first.</summary>
public sealed class CountOrderPaid(HandlerScript script) : IDomainEventHandler<OrderPaid>
{
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        script.Record(nameof(CountOrderPaid), domainEvent);
        return ValueTask.CompletedTask;
    }
}

/// <summary>Consumer in orders; does what the <see cref="HandlerScript"/> says.</summary>
public sealed class MarkOrderPaid(HandlerScript script, IServiceProvider scope) : IIntegrationEventHandler<PaymentSucceededIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(PaymentSucceededIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken) =>
        script.RunAsync(nameof(MarkOrderPaid), integrationEvent, context, scope);
}

/// <summary>Consumer in shipping; does what the <see cref="HandlerScript"/> says.</summary>
public sealed class ShipOrder(HandlerScript script, IServiceProvider scope) : IIntegrationEventHandler<OrderPaidIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(OrderPaidIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken) =>
        script.RunAsync(nameof(ShipOrder), integrationEvent, context, scope);
}

/// <summary>A domain event handler that fails: the save must fail with it.</summary>
public sealed class RefuseOrderPaid : IDomainEventHandler<OrderPaid>
{
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Refused.");
}
