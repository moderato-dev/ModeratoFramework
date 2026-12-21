using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Moderato.Context;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.StronglyTypedValues;

namespace Moderato.Messaging.Tests.Fixtures;

/// <summary>
/// Builds a service provider with the orders/payments/shipping sample, fake time and a recording transport.
/// </summary>
public static class MessagingTestHost
{
    public static readonly string OrderPaidType = OrderPaidIntegrationEvent.MessageType;
    public static readonly string PaymentSucceededType = PaymentSucceededIntegrationEvent.MessageType;
    public static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    public static ServiceCollection Services(FakeTimeProvider time, HandlerScript script)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMetrics();
        services.AddSingleton<TimeProvider>(time);
        services.AddSingleton(script);
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IStronglyTypedValueCatalog>(TestsStronglyTypedValues.Catalog));
        return services;
    }

    /// <summary>orders publishes OrderPaid and consumes PaymentSucceeded; shipping consumes OrderPaid.</summary>
    public static IServiceCollection AddSample(this IServiceCollection services) =>
        services
            .AddMessaging("orders", m => m
                .Publishes<OrderPaidIntegrationEvent>()
                .On<PaymentSucceededIntegrationEvent>().HandleWith<MarkOrderPaid>()
                .Handles<OrderPaid, PublishOrderPaid>()
                .UseInMemoryStores())
            .AddMessaging("shipping", m => m
                .On<OrderPaidIntegrationEvent>().HandleWith<ShipOrder>()
                .UseInMemoryStores());

    public static ServiceProvider Build(this IServiceCollection services) =>
        services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

    public static InMemoryOutboxStore OutboxStore(this IServiceProvider provider, string module = "orders") =>
        (InMemoryOutboxStore)provider.GetRequiredKeyedService<IOutboxStore>(module);

    /// <summary>Publishes in a request scope of <paramref name="userId"/>, like a handler would.</summary>
    public static void Publish<TEvent>(
        this IServiceProvider provider,
        TEvent integrationEvent,
        string? partitionKey = null,
        string? userId = null)
        where TEvent : class, Contracts.IIntegrationEvent
    {
        using var scope = provider.CreateScope();
        if (userId is not null)
        {
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(userId);
        }

        scope.ServiceProvider.GetRequiredKeyedService<IOutbox>("orders").Publish(integrationEvent, partitionKey);
    }
}
