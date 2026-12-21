using System.Text.Json.Nodes;
using Moderato.Messaging.AzureServiceBus.Tests.Fixtures;

namespace Moderato.Messaging.AzureServiceBus.Tests;

public sealed class GeneratingTheInfrastructure
{
    private static ServiceBusTopology Shop(ServiceBusTopologySettings? settings = null) =>
        ServiceBusTopology.FromRegistry(Registries.Shop(), settings ?? new ServiceBusTopologySettings());

    [Fact]
    public void Writes_topics_with_the_arm_properties_bicep_passes_through()
    {
        var topic = JsonNode.Parse(Shop().ToJson())!["topics"]![1]!;

        Assert.Equal("payments", (string?)topic["name"]);
        Assert.Equal("payments", (string?)topic["module"]);
        Assert.True((bool?)topic["properties"]!["requiresDuplicateDetection"]);
        Assert.Equal("PT10M", (string?)topic["properties"]!["duplicateDetectionHistoryTimeWindow"]);
        Assert.Equal("P14D", (string?)topic["properties"]!["defaultMessageTimeToLive"]);
        Assert.True((bool?)topic["properties"]!["supportOrdering"]);
    }

    [Fact]
    public void Writes_subscriptions_with_sessions_dead_lettering_and_a_default_rule_that_filters_on_the_message_type()
    {
        var subscription = JsonNode.Parse(Shop().ToJson())!["subscriptions"]![1]!;

        Assert.Equal((
            "payments",
            "orders.payments.payment-succeeded.v1",
            "orders.payments.payment-succeeded.v1",
            "orders",
            Registries.PaymentSucceededType), (
            (string?)subscription["topic"],
            (string?)subscription["name"],
            (string?)subscription["subscription"],
            (string?)subscription["module"],
            (string?)subscription["messageType"]));
        var properties = subscription["properties"]!;
        Assert.True((bool?)properties["requiresSession"]);
        Assert.Equal(10, (int?)properties["maxDeliveryCount"]);
        Assert.Equal("PT1M", (string?)properties["lockDuration"]);
        Assert.Equal("P14D", (string?)properties["defaultMessageTimeToLive"]);
        Assert.True((bool?)properties["deadLetteringOnMessageExpiration"]);
        Assert.True((bool?)properties["deadLetteringOnFilterEvaluationExceptions"]);
        var rule = subscription["rule"]!;
        Assert.Equal("$Default", (string?)rule["name"]);
        Assert.Equal("CorrelationFilter", (string?)rule["properties"]!["filterType"]);
        Assert.Equal(Registries.PaymentSucceededType, (string?)rule["properties"]!["correlationFilter"]!["label"]);
    }

    [Fact]
    public void Writes_the_settings_into_every_entity()
    {
        var settings = new ServiceBusTopologySettings
        {
            MaxDeliveryCount = 5,
            LockDuration = TimeSpan.FromSeconds(30),
            DuplicateDetectionWindow = TimeSpan.FromHours(1),
            MessageTimeToLive = TimeSpan.FromDays(7),
        };

        var json = JsonNode.Parse(Shop(settings).ToJson())!;

        Assert.All(
            json["topics"]!.AsArray(),
            topic => Assert.Equal("PT1H", (string?)topic!["properties"]!["duplicateDetectionHistoryTimeWindow"]));
        Assert.All(json["subscriptions"]!.AsArray(), subscription =>
        {
            Assert.Equal(5, (int?)subscription!["properties"]!["maxDeliveryCount"]);
            Assert.Equal("PT30S", (string?)subscription["properties"]!["lockDuration"]);
            Assert.Equal("P7D", (string?)subscription["properties"]!["defaultMessageTimeToLive"]);
        });
    }

    [Fact]
    public void Writes_an_emulator_config_for_its_one_preset_namespace()
    {
        var config = JsonNode.Parse(Shop().ToEmulatorConfig())!["UserConfig"]!;

        var ns = Assert.Single(config["Namespaces"]!.AsArray())!;
        Assert.Equal("sbemulatorns", (string?)ns["Name"]);
        Assert.Empty(ns["Queues"]!.AsArray());
        var topic = ns["Topics"]![1]!;
        Assert.Equal("payments", (string?)topic["Name"]);
        Assert.True((bool?)topic["Properties"]!["RequiresDuplicateDetection"]);
        var subscription = Assert.Single(topic["Subscriptions"]!.AsArray())!;
        Assert.Equal("orders.payments.payment-succeeded.v1", (string?)subscription["Name"]);
        Assert.True((bool?)subscription["Properties"]!["RequiresSession"]);
        Assert.Equal(10, (int?)subscription["Properties"]!["MaxDeliveryCount"]);
        var rule = Assert.Single(subscription["Rules"]!.AsArray())!;
        Assert.Equal("$Default", (string?)rule["Name"]);
        Assert.Equal("Correlation", (string?)rule["Properties"]!["FilterType"]);
        Assert.Equal(Registries.PaymentSucceededType, (string?)rule["Properties"]!["CorrelationFilter"]!["Label"]);
        Assert.Equal("Console", (string?)config["Logging"]!["Type"]);
    }

    [Fact]
    public void Caps_the_time_to_live_in_the_emulator_config_at_the_emulators_one_hour_maximum()
    {
        var config = JsonNode.Parse(Shop().ToEmulatorConfig())!["UserConfig"]!["Namespaces"]![0]!["Topics"]![1]!;

        Assert.Equal("PT1H", (string?)config["Properties"]!["DefaultMessageTimeToLive"]);
        Assert.Equal("PT1H", (string?)config["Subscriptions"]![0]!["Properties"]!["DefaultMessageTimeToLive"]);
    }

    [Fact]
    public void Caps_the_duplicate_detection_window_in_the_emulator_config_at_the_emulators_five_minute_maximum()
    {
        var topic = JsonNode.Parse(Shop().ToEmulatorConfig())!["UserConfig"]!["Namespaces"]![0]!["Topics"]![1]!;

        Assert.Equal("PT5M", (string?)topic["Properties"]!["DuplicateDetectionHistoryTimeWindow"]);
    }

    [Fact]
    public void Finds_no_differences_between_the_registry_and_infrastructure_declared_from_it()
    {
        var topology = Shop();

        Assert.Empty(topology.FindDifferences(topology.ToJson()));
    }

    [Fact]
    public void Keeps_the_infrastructure_bicep_loads_in_step_with_the_registry()
    {
        // The convention test an app writes: Infrastructure/servicebus.bicep loads this file with loadJsonContent.
        var declared = File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Infrastructure", "servicebus-topology.json"));

        Assert.Empty(Shop().FindDifferences(declared));
    }

    [Fact]
    public void Keeps_the_emulator_config_compose_mounts_in_step_with_the_registry()
    {
        // Infrastructure/compose.servicebus.yaml mounts this file; an app regenerates it with ToEmulatorConfig() when
        // this fails.
        var mounted = JsonNode.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Infrastructure", "servicebus-emulator.json")));

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Shop().ToEmulatorConfig()), mounted));
    }

    [Fact]
    public void Reports_a_subscription_the_declared_infrastructure_lacks()
    {
        var declared = JsonNode.Parse(Shop().ToJson())!;
        declared["subscriptions"]!.AsArray().RemoveAt(0);

        var difference = Assert.Single(Shop().FindDifferences(declared.ToJsonString()));

        Assert.Contains("shipping.orders.order-paid.v1", difference, StringComparison.Ordinal);
        Assert.Contains("missing", difference, StringComparison.Ordinal);
    }

    [Fact]
    public void Reports_a_declared_subscription_no_module_registers()
    {
        var declared = JsonNode.Parse(Shop().ToJson())!;
        var stale = declared["subscriptions"]![0]!.DeepClone();
        stale["name"] = "billing.orders.order-paid.v1";
        declared["subscriptions"]!.AsArray().Add(stale);

        var difference = Assert.Single(Shop().FindDifferences(declared.ToJsonString()));

        Assert.Contains("billing.orders.order-paid.v1", difference, StringComparison.Ordinal);
        Assert.Contains("not in the registry", difference, StringComparison.Ordinal);
    }

    [Fact]
    public void Reports_a_setting_that_differs_from_the_registry_and_settings()
    {
        var declared = JsonNode.Parse(Shop().ToJson())!;
        declared["subscriptions"]![0]!["properties"]!["requiresSession"] = false;
        declared["topics"]![0]!["properties"]!["requiresDuplicateDetection"] = false;

        var differences = Shop().FindDifferences(declared.ToJsonString());

        Assert.Equal(2, differences.Count);
        Assert.Contains(differences, difference => difference.Contains("requiresSession", StringComparison.Ordinal));
        Assert.Contains(
            differences,
            difference => difference.Contains("requiresDuplicateDetection", StringComparison.Ordinal));
    }

    [Fact]
    public void Reports_a_rule_that_filters_on_another_message_type()
    {
        var declared = JsonNode.Parse(Shop().ToJson())!;
        declared["subscriptions"]![0]!["rule"]!["properties"]!["correlationFilter"]!["label"] = "orders.order-paid.v2";

        var difference = Assert.Single(Shop().FindDifferences(declared.ToJsonString()));

        Assert.Contains("orders.order-paid.v2", difference, StringComparison.Ordinal);
    }
}
