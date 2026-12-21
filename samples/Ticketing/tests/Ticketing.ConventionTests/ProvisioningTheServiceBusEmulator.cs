using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;

namespace Ticketing.ConventionTests;

/// <summary>
/// <c>compose/servicebus-emulator.json</c> (the emulator's topics and subscriptions) is the topology of the modules'
/// messaging registry: a module that publishes or subscribes to a new type must regenerate it. Regenerate:
/// <c>MODERATO_WRITE_EMULATOR_CONFIG=compose/servicebus-emulator.json dotnet test --project
/// tests/Ticketing.ConventionTests</c>
/// (relative to the app root).
/// </summary>
public sealed class ProvisioningTheServiceBusEmulator(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public async Task The_emulator_config_in_compose_holds_every_topic_and_subscription_of_the_modules()
    {
        var topology = ServiceBusTopology.FromRegistry(
            host.Services.GetRequiredService<IMessagingRegistry>(),
            new ServiceBusTopologySettings());
        var expected = topology.ToEmulatorConfig();
        if (Environment.GetEnvironmentVariable("MODERATO_WRITE_EMULATOR_CONFIG") is { Length: > 0 } target)
            await File.WriteAllTextAsync(
                Path.Combine(AppRoot(), target),
                expected,
                TestContext.Current.CancellationToken);

        var committed = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "compose", "servicebus-emulator.json"),
            TestContext.Current.CancellationToken);

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(committed)),
            "compose/servicebus-emulator.json is out of date: regenerate it (see the class summary).");
    }

    private static string AppRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Ticketing.slnx")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException(
            "Ticketing.slnx not found above the test output.");
    }
}
