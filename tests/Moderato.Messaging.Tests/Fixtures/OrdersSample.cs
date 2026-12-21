using Moderato.Contracts;
using Moderato.Domain;
using Moderato.Messaging.Abstractions;
using Moderato.StronglyTypedValues;

namespace Moderato.Messaging.Tests.Fixtures;

/// <summary>A strongly typed ID in a message body.</summary>
[StronglyTypedId]
public readonly partial record struct OrderId(long Value);

/// <summary>Domain event of the orders module.</summary>
public sealed record OrderPaid(OrderId OrderId, decimal Amount) : IDomainEvent;

/// <summary>Domain event nobody handles.</summary>
public sealed record OrderViewed(OrderId OrderId) : IDomainEvent;

/// <summary>Integration event published by orders.</summary>
public sealed record OrderPaidIntegrationEvent(
    OrderId OrderId,
    decimal Amount) : IIntegrationEvent<OrderPaidIntegrationEvent>
{
    public static string MessageType => "orders.order-paid.v1";
}

/// <summary>Integration event published by payments, consumed by orders.</summary>
public sealed record PaymentSucceededIntegrationEvent(
    OrderId OrderId) : IIntegrationEvent<PaymentSucceededIntegrationEvent>
{
    public static string MessageType => "payments.payment-succeeded.v1";
}

/// <summary>Not registered anywhere.</summary>
public sealed record UnregisteredIntegrationEvent(int Value) : IIntegrationEvent<UnregisteredIntegrationEvent>
{
    public static string MessageType => "orders.unregistered.v1";
}

/// <summary>A copy-paste mistake: the wire name of <see cref="OrderPaidIntegrationEvent"/>.</summary>
public sealed record OrderPaidCopyIntegrationEvent(OrderId OrderId) : IIntegrationEvent<OrderPaidCopyIntegrationEvent>
{
    public static string MessageType => "orders.order-paid.v1";
}

/// <summary>A wire name without a version.</summary>
public sealed record BadlyNamedIntegrationEvent(int Value) : IIntegrationEvent<BadlyNamedIntegrationEvent>
{
#pragma warning disable MOD0601 // The registration must refuse it at run time too.
    public static string MessageType => "orders.badly-named";
#pragma warning restore MOD0601
}

/// <summary>Published by a module of its own (process-wide meters and listeners).</summary>
public sealed record ObservedOrderPaidIntegrationEvent(
    OrderId OrderId,
    decimal Amount) : IIntegrationEvent<ObservedOrderPaidIntegrationEvent>
{
    public static string MessageType => "observedOrders.order-paid.v1";
}

/// <summary>Translates the domain event into the integration event.</summary>
public sealed class PublishOrderPaid(
    HandlerScript script
) : IDomainEventHandler<OrderPaid>
{
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        script.Record(nameof(PublishOrderPaid), domainEvent);
        outbox.Publish(
            new OrderPaidIntegrationEvent(domainEvent.OrderId, domainEvent.Amount),
            domainEvent.OrderId.ToString());
        return ValueTask.CompletedTask;
    }
}

/// <summary>A second handler of the same domain event: runs after the first.</summary>
public sealed class CountOrderPaid(
    HandlerScript script
) : IDomainEventHandler<OrderPaid>
{
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken)
    {
        script.Record(nameof(CountOrderPaid), domainEvent);
        return ValueTask.CompletedTask;
    }
}

/// <summary>Consumer in orders; does what the <see cref="HandlerScript"/> says.</summary>
public sealed class MarkOrderPaid(
    HandlerScript script,
    IServiceProvider scope
) : IIntegrationEventHandler<PaymentSucceededIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        PaymentSucceededIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        script.RunAsync(nameof(MarkOrderPaid), integrationEvent, context, scope);
}

/// <summary>Consumer in shipping; does what the <see cref="HandlerScript"/> says.</summary>
public sealed class ShipOrder(
    HandlerScript script,
    IServiceProvider scope
) : IIntegrationEventHandler<OrderPaidIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        OrderPaidIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        script.RunAsync(nameof(ShipOrder), integrationEvent, context, scope);
}

/// <summary>Handles <see cref="BadlyNamedIntegrationEvent"/>.</summary>
public sealed class IgnoreBadlyNamed : IIntegrationEventHandler<BadlyNamedIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        BadlyNamedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(MessageOutcome.Handled);
}

/// <summary>Handles <see cref="UnregisteredIntegrationEvent"/>.</summary>
public sealed class IgnoreUnregistered : IIntegrationEventHandler<UnregisteredIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        UnregisteredIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(MessageOutcome.Handled);
}

/// <summary>A domain event handler that fails: the save must fail with it.</summary>
public sealed class RefuseOrderPaid : IDomainEventHandler<OrderPaid>
{
    public ValueTask HandleAsync(OrderPaid domainEvent, IOutbox outbox, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Refused.");
}
