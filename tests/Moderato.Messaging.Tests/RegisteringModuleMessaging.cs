using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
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
        Assert.Equal(
            new MessagePublication("orders", MessagingTestHost.OrderPaidType, typeof(OrderPaidIntegrationEvent)),
            Assert.Single(registry.Publications));
        Assert.Equal(
            [
                new MessageSubscription(
                    "orders.payments.payment-succeeded.v1",
                    "orders",
                    MessagingTestHost.PaymentSucceededType,
                    typeof(PaymentSucceededIntegrationEvent),
                    typeof(MarkOrderPaid)),
                new MessageSubscription(
                    "shipping.orders.order-paid.v1",
                    "shipping",
                    MessagingTestHost.OrderPaidType,
                    typeof(OrderPaidIntegrationEvent),
                    typeof(ShipOrder)),
            ],
            registry.Subscriptions);
        Assert.Equal(
            new DomainEventHandlerRegistration("orders", typeof(OrderPaid), typeof(PublishOrderPaid)),
            Assert.Single(registry.DomainEventHandlers));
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
    [InlineData("orders.order-paid.v1\n")]
    public void A_message_type_is_module_dot_kebab_name_dot_version(string messageType) =>
        Assert.False(MessageTypeName.IsValid(messageType));

    [Theory]
    [InlineData("orders.order-paid.v1")]
    [InlineData("orders.billing.order-paid.v12")]
    [InlineData("moderatoAudit.audit-recorded.v1")]
    public void Accepts_versioned_names_with_one_or_more_segments(string messageType) =>
        Assert.True(MessageTypeName.IsValid(messageType));

    [Fact]
    public void Reads_the_wire_name_from_the_published_event()
    {
        var registry = Registry(
            services => services.AddMessaging("orders", m => m.Publishes<OrderPaidIntegrationEvent>()));

        Assert.Equal(OrderPaidIntegrationEvent.MessageType, Assert.Single(registry.Publications).MessageType);
    }

    [Fact]
    public void Reads_the_wire_name_from_the_subscribed_event()
    {
        var registry = Registry(
            services => services.AddMessaging(
                "orders",
                m => m.On<PaymentSucceededIntegrationEvent>().HandleWith<MarkOrderPaid>()));

        Assert.Equal(PaymentSucceededIntegrationEvent.MessageType, Assert.Single(registry.Subscriptions).MessageType);
    }

    [Fact]
    public void Rejects_a_published_event_whose_wire_name_breaks_the_pattern() =>
        Assert.Throws<ArgumentException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging("orders", m => m.Publishes<BadlyNamedIntegrationEvent>()));

    [Fact]
    public void Rejects_a_subscribed_event_whose_wire_name_breaks_the_pattern() =>
        Assert.Throws<ArgumentException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging("orders", m => m.On<BadlyNamedIntegrationEvent>().HandleWith<IgnoreBadlyNamed>()));

    [Fact]
    public void Rejects_publishing_an_event_of_another_module()
    {
        var error = Assert.Throws<ArgumentException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging("archive", m => m.Publishes<OrderPaidIntegrationEvent>()));

        Assert.Contains("archive.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_a_subscription_without_a_handler()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging("orders", m => m.On<PaymentSucceededIntegrationEvent>()));

        Assert.Contains(nameof(PaymentSucceededIntegrationEvent), error.Message, StringComparison.Ordinal);
        Assert.Contains("HandleWith", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_a_module_name_that_is_not_camel_case() =>
        Assert.Throws<ArgumentException>(
            () => MessagingTestHost.Services(_time, _script).AddMessaging("Orders", _ => { }));

    [Fact]
    public void Rejects_the_same_module_twice() =>
        Assert.Throws<InvalidOperationException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging("orders", _ => { })
            .AddMessaging("orders", _ => { }));

    [Fact]
    public void Rejects_the_same_subscription_twice_in_a_module() =>
        Assert.Throws<InvalidOperationException>(() => MessagingTestHost.Services(
            _time,
            _script).AddMessaging("orders", m => m
            .On<PaymentSucceededIntegrationEvent>().HandleWith<MarkOrderPaid>()
            .On<PaymentSucceededIntegrationEvent>().HandleWith<MarkOrderPaid>()));

    [Fact]
    public void Rejects_the_same_domain_event_handler_twice() =>
        Assert.Throws<InvalidOperationException>(() => MessagingTestHost.Services(
            _time,
            _script).AddMessaging("orders", m => m
            .Handles<OrderPaid, PublishOrderPaid>()
            .Handles<OrderPaid, PublishOrderPaid>()));

    [Fact]
    public void Rejects_two_event_types_with_the_same_wire_name()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging(
                "orders",
                m => m.Publishes<OrderPaidIntegrationEvent>().Publishes<OrderPaidCopyIntegrationEvent>()));

        Assert.Contains(OrderPaidIntegrationEvent.MessageType, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_the_same_event_type_published_twice() =>
        Assert.Throws<InvalidOperationException>(() => MessagingTestHost.Services(_time, _script)
            .AddMessaging(
                "orders",
                m => m.Publishes<OrderPaidIntegrationEvent>().Publishes<OrderPaidIntegrationEvent>()));

    [Fact]
    public void Refuses_a_handler_added_after_the_module_registration_is_sealed()
    {
        IntegrationEventSubscriptionBuilder<PaymentSucceededIntegrationEvent>? kept = null;
        MessagingTestHost.Services(_time, _script).AddMessaging("orders", m =>
        {
            kept = m.On<PaymentSucceededIntegrationEvent>();
            kept.HandleWith<MarkOrderPaid>();
        });

        var error = Assert.Throws<InvalidOperationException>(() => kept!.HandleWith<MarkOrderPaid>());

        Assert.Contains("after services.AddMessaging", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Registers_a_framework_message_family_under_a_module_dependent_name()
    {
        var registry = Registry(services => services
            .AddMessaging("orders", m => m.PublishesAs<UnregisteredIntegrationEvent>("orders.family-member.v1"))
            .AddMessaging(
                "archive",
                m => m.SubscribesAs<UnregisteredIntegrationEvent, IgnoreUnregistered>("orders.family-member.v1")));

        Assert.Equal("orders.family-member.v1", Assert.Single(registry.Publications).MessageType);
        Assert.Equal("archive.orders.family-member.v1", Assert.Single(registry.Subscriptions).Name);
    }
}
