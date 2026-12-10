using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging.AzureServiceBus.Tests.Fixtures;

namespace Moderato.Messaging.AzureServiceBus.Tests;

public sealed class ComputingTheTopology
{
    private static readonly ServiceBusTopologySettings Settings = new();

    [Fact]
    public void Creates_one_topic_per_publishing_module()
    {
        var topology = ServiceBusTopology.FromRegistry(Registries.Shop(), Settings);

        Assert.Equal(["orders", "payments"], topology.Topics.Select(topic => topic.Name));
        Assert.All(topology.Topics, topic => Assert.Equal(topic.Name, topic.Module));
    }

    [Fact]
    public void Creates_the_topic_of_a_subscribed_message_type_even_when_its_publisher_runs_in_another_host()
    {
        var registry = Registries.Of(services => services.AddMessaging("shipping", m => m.Subscribes<OrderPaid, IgnoreHandler>(Registries.OrderPaidType)));

        var topology = ServiceBusTopology.FromRegistry(registry, Settings);

        Assert.Equal("orders", Assert.Single(topology.Topics).Name);
    }

    [Fact]
    public void Creates_one_subscription_per_consuming_module_and_message_type_on_the_topic_of_the_publisher()
    {
        var topology = ServiceBusTopology.FromRegistry(Registries.Shop(), Settings);

        Assert.Equal(
            [
                new ServiceBusSubscriptionDefinition("orders", "shipping.orders.order-paid.v1", "shipping.orders.order-paid.v1", "shipping", Registries.OrderPaidType),
                new ServiceBusSubscriptionDefinition("payments", "orders.payments.payment-succeeded.v1", "orders.payments.payment-succeeded.v1", "orders", Registries.PaymentSucceededType),
            ],
            topology.Subscriptions);
    }

    [Fact]
    public void Shortens_a_subscription_name_beyond_the_service_bus_limit_and_keeps_the_registry_name()
    {
        const string longType = "payments.payment-succeeded-with-strong-customer-authentication.v1";
        var registry = Registries.Of(services => services.AddMessaging("notifications", m => m.Subscribes<PaymentSucceeded, IgnoreHandler>(longType)));

        var subscription = Assert.Single(ServiceBusTopology.FromRegistry(registry, Settings).Subscriptions);

        Assert.Equal(ServiceBusNames.Fit($"notifications.{longType}", ServiceBusNames.MaxSubscriptionNameLength), subscription.Name);
        Assert.Equal($"notifications.{longType}", subscription.Subscription);
    }

    [Fact]
    public void Finds_the_topic_of_a_message_type_from_its_module_prefix()
    {
        var topology = ServiceBusTopology.FromRegistry(Registries.Shop(), Settings);

        Assert.Equal("payments", ServiceBusTopology.TopicFor(Registries.PaymentSucceededType));
        Assert.Equal("billing", ServiceBusTopology.TopicFor("billing.invoice-sent.v1"));
    }

    [Fact]
    public void Finds_a_subscription_by_its_registry_name()
    {
        var topology = ServiceBusTopology.FromRegistry(Registries.Shop(), Settings);

        Assert.Equal("orders", topology.FindSubscription("shipping.orders.order-paid.v1")?.Topic);
        Assert.Null(topology.FindSubscription("shipping.unknown.v1"));
    }

    [Fact]
    public void Rejects_topics_that_differ_only_in_case_because_service_bus_names_ignore_case()
    {
        var registry = Registries.Of(services => services
            .AddMessaging("orderLines", m => m.Publishes<OrderPaid>("orderLines.order-paid.v1"))
            .AddMessaging("orderlines", m => m.Publishes<PaymentSucceeded>("orderlines.payment-succeeded.v1")));

        var exception = Assert.Throws<InvalidOperationException>(() => ServiceBusTopology.FromRegistry(registry, Settings));

        Assert.Contains("orderLines", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Lists_entities_in_name_order_whatever_the_registration_order()
    {
        var reversed = Registries.Of(services => services
            .AddMessaging("shipping", m => m.Subscribes<OrderPaid, IgnoreHandler>(Registries.OrderPaidType))
            .AddMessaging("orders", m => m
                .Subscribes<PaymentSucceeded, IgnoreHandler>(Registries.PaymentSucceededType)
                .Publishes<OrderPaid>(Registries.OrderPaidType))
            .AddMessaging("payments", m => m.Publishes<PaymentSucceeded>(Registries.PaymentSucceededType)));

        Assert.Equal(ServiceBusTopology.FromRegistry(Registries.Shop(), Settings).ToJson(), ServiceBusTopology.FromRegistry(reversed, Settings).ToJson());
    }
}
