using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.Tests.Fixtures;

namespace Moderato.Messaging.Tests;

public sealed class RegisteringModuleMessaging
{
    private readonly FakeTimeProvider _time = new(MessagingTestHost.Start);
    private readonly HandlerScript _script = new();

    private IMessagingRegistry Registry(Action<IServiceCollection> configure)
    {
        var services = MessagingTestHost.Services(_time, _script);
        configure(services);
        return services.Build().GetRequiredService<IMessagingRegistry>();
    }

    [Fact]
    public void Lists_publications_subscriptions_and_domain_event_handlers_per_module()
    {
        var registry = Registry(services => services.AddSample());

        Assert.Equal(["orders", "shipping"], registry.Modules);
        Assert.Equal(new MessagePublication("orders", MessagingTestHost.OrderPaidType, typeof(OrderPaidIntegrationEvent)), Assert.Single(registry.Publications));
        Assert.Equal(
            [
                new MessageSubscription("orders.payments.payment-succeeded.v1", "orders", MessagingTestHost.PaymentSucceededType, typeof(PaymentSucceededIntegrationEvent), typeof(MarkOrderPaid)),
                new MessageSubscription("shipping.orders.order-paid.v1", "shipping", MessagingTestHost.OrderPaidType, typeof(OrderPaidIntegrationEvent), typeof(ShipOrder)),
            ],
            registry.Subscriptions);
        Assert.Equal(new DomainEventHandlerRegistration("orders", typeof(OrderPaid), typeof(PublishOrderPaid)), Assert.Single(registry.DomainEventHandlers));
    }

    [Fact]
    public void Finds_the_subscriptions_of_a_message_type()
    {
        var registry = Registry(services => services.AddSample());

        Assert.Equal("shipping", Assert.Single(registry.SubscriptionsFor(MessagingTestHost.OrderPaidType)).Module);
        Assert.Empty(registry.SubscriptionsFor("billing.invoice-sent.v1"));
    }

    [Fact]
    public void Registers_the_handlers_as_scoped_services()
    {
        var services = MessagingTestHost.Services(_time, _script).AddSample();

        Assert.Equal(ServiceLifetime.Scoped, services.Single(d => d.ServiceType == typeof(MarkOrderPaid)).Lifetime);
        Assert.Equal(ServiceLifetime.Scoped, services.Single(d => d.ServiceType == typeof(PublishOrderPaid)).Lifetime);
    }

    [Theory]
    [InlineData("orders.order-paid")]
    [InlineData("orders.OrderPaid.v1")]
    [InlineData("orders.v1")]
    [InlineData("orders.order-paid.v0")]
    [InlineData("orders.order--paid.v1")]
    [InlineData("Orders.order-paid.v1")]
    public void Rejects_a_message_type_that_is_not_module_dot_kebab_name_dot_version(string messageType) =>
        Assert.Throws<ArgumentException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging("orders", m => m.Publishes<OrderPaidIntegrationEvent>(messageType)));

    [Fact]
    public void Rejects_a_published_message_type_of_another_module()
    {
        var error = Assert.Throws<ArgumentException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging("orders", m => m.Publishes<OrderPaidIntegrationEvent>("payments.order-paid.v1")));

        Assert.Contains("orders.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Accepts_a_versioned_name_with_several_segments() =>
        Registry(services => services.AddMessaging("orders", m => m.Publishes<OrderPaidIntegrationEvent>("orders.billing.order-paid.v12")));

    [Fact]
    public void Rejects_a_module_name_that_is_not_camel_case() =>
        Assert.Throws<ArgumentException>(() => MessagingTestHost.Services(_time, _script).AddMessaging("Orders", _ => { }));

    [Fact]
    public void Rejects_the_same_module_twice() =>
        Assert.Throws<InvalidOperationException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging("orders", _ => { })
            .AddMessaging("orders", _ => { }));

    [Fact]
    public void Rejects_the_same_subscription_twice_in_a_module() =>
        Assert.Throws<InvalidOperationException>(() => MessagingTestHost.Services(_time, _script).AddMessaging("orders", m => m
            .Subscribes<PaymentSucceededIntegrationEvent, MarkOrderPaid>(MessagingTestHost.PaymentSucceededType)
            .Subscribes<PaymentSucceededIntegrationEvent, MarkOrderPaid>(MessagingTestHost.PaymentSucceededType)));

    [Fact]
    public void Rejects_the_same_domain_event_handler_twice() =>
        Assert.Throws<InvalidOperationException>(() => MessagingTestHost.Services(_time, _script).AddMessaging("orders", m => m
            .Handles<OrderPaid, PublishOrderPaid>()
            .Handles<OrderPaid, PublishOrderPaid>()));

    [Fact]
    public void Rejects_one_message_type_published_by_two_registrations()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Registry(services => services
            .AddMessaging("orders", m => m.Publishes<OrderPaidIntegrationEvent>(MessagingTestHost.OrderPaidType))
            .AddMessaging("archive", m => m.Publishes<UnregisteredIntegrationEvent>("archive.order-paid.v1").Publishes<PaymentSucceededIntegrationEvent>("archive.order-paid.v1"))));

        Assert.Contains("archive.order-paid.v1", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_one_event_type_published_under_two_names()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Registry(services => services
            .AddMessaging("orders", m => m.Publishes<OrderPaidIntegrationEvent>(MessagingTestHost.OrderPaidType))
            .AddMessaging("payments", m => m.Publishes<OrderPaidIntegrationEvent>("payments.order-paid.v1"))));

        Assert.Contains(nameof(OrderPaidIntegrationEvent), error.Message, StringComparison.Ordinal);
    }
}
