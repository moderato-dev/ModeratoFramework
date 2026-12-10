using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.AzureServiceBus.Tests.Fixtures;

public sealed record PaymentSucceeded(int OrderId) : IIntegrationEvent;

public sealed record OrderPaid(int OrderId) : IIntegrationEvent;

public sealed class IgnoreHandler : IIntegrationEventHandler<PaymentSucceeded>, IIntegrationEventHandler<OrderPaid>
{
    public Task<MessageOutcome> HandleAsync(PaymentSucceeded integrationEvent, MessageContext context, CancellationToken cancellationToken) =>
        Task.FromResult(MessageOutcome.Handled);

    public Task<MessageOutcome> HandleAsync(OrderPaid integrationEvent, MessageContext context, CancellationToken cancellationToken) =>
        Task.FromResult(MessageOutcome.Handled);
}

/// <summary>Real registries (the one <c>AddMessaging</c> builds), so names are validated exactly as in an app.</summary>
public static class Registries
{
    public const string PaymentSucceededType = "payments.payment-succeeded.v1";
    public const string OrderPaidType = "orders.order-paid.v1";

    /// <summary>payments publishes PaymentSucceeded; orders consumes it and publishes OrderPaid; shipping consumes OrderPaid.</summary>
    public static IMessagingRegistry Shop() => Of(services => services
        .AddMessaging("payments", m => m.Publishes<PaymentSucceeded>(PaymentSucceededType))
        .AddMessaging("orders", m => m
            .Publishes<OrderPaid>(OrderPaidType)
            .Subscribes<PaymentSucceeded, IgnoreHandler>(PaymentSucceededType))
        .AddMessaging("shipping", m => m.Subscribes<OrderPaid, IgnoreHandler>(OrderPaidType)));

    public static IMessagingRegistry Of(Action<IServiceCollection> configure)
    {
        var services = new ServiceCollection();
        configure(services);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IMessagingRegistry>();
    }
}
