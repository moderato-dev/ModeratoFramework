using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.AzureServiceBus.Tests.Fixtures;

public sealed record PaymentSucceeded(int OrderId) : IIntegrationEvent<PaymentSucceeded>
{
    public static string MessageType => Registries.PaymentSucceededType;
}

public sealed record OrderPaid(int OrderId) : IIntegrationEvent<OrderPaid>
{
    public static string MessageType => Registries.OrderPaidType;
}

public sealed record StrongPaymentSucceeded(int OrderId) : IIntegrationEvent<StrongPaymentSucceeded>
{
    public static string MessageType => "payments.payment-succeeded-with-strong-customer-authentication.v1";
}

public sealed record OrderLinePaid(int OrderId) : IIntegrationEvent<OrderLinePaid>
{
    public static string MessageType => "orderLines.order-paid.v1";
}

public sealed record LowerCaseOrderLinePaid(int OrderId) : IIntegrationEvent<LowerCaseOrderLinePaid>
{
    public static string MessageType => "orderlines.payment-succeeded.v1";
}

public sealed class IgnoreHandler
    : IIntegrationEventHandler<PaymentSucceeded>,
        IIntegrationEventHandler<OrderPaid>,
        IIntegrationEventHandler<StrongPaymentSucceeded>
{
    public Task<MessageOutcome> HandleAsync(
        StrongPaymentSucceeded integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(MessageOutcome.Handled);

    public Task<MessageOutcome> HandleAsync(
        PaymentSucceeded integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(MessageOutcome.Handled);

    public Task<MessageOutcome> HandleAsync(
        OrderPaid integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(MessageOutcome.Handled);
}

/// <summary>
/// Real registries (the one <c>AddMessaging</c> builds), so names are validated exactly as in an app.
/// </summary>
public static class Registries
{
    public const string PaymentSucceededType = "payments.payment-succeeded.v1";
    public const string OrderPaidType = "orders.order-paid.v1";

    /// <summary>
    /// payments publishes PaymentSucceeded; orders consumes it and publishes OrderPaid; shipping consumes OrderPaid.
    /// </summary>
    public static IMessagingRegistry Shop() => Of(services => services
        .AddMessaging("payments", m => m.Publishes<PaymentSucceeded>())
        .AddMessaging("orders", m => m
            .Publishes<OrderPaid>()
            .On<PaymentSucceeded>().HandleWith<IgnoreHandler>())
        .AddMessaging("shipping", m => m.On<OrderPaid>().HandleWith<IgnoreHandler>()));

    public static IMessagingRegistry Of(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection();
        configure(services);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IMessagingRegistry>();
    }
}
