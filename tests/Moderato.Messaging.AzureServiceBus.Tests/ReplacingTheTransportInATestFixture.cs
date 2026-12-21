using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging.InProcess;

namespace Moderato.Messaging.AzureServiceBus.Tests;

/// <summary>
/// The host chooses the transport in code (in-process in Development and Testing); a test fixture that runs the
/// production transport replaces it after the host registered its services (<c>ConfigureTestServices</c>).
/// </summary>
public sealed class ReplacingTheTransportInATestFixture
{
    [Fact]
    public void Leaves_only_the_new_transport_registered()
    {
        var services = new ServiceCollection();
        services.AddModeratoMessaging(messaging => messaging.UseInProcess());

        services.ReplaceModeratoMessagingTransport(messaging => messaging.UseAzureServiceBus());

        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IMessageTransport));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(MessageReceiving));
        Assert.DoesNotContain(
            services,
            descriptor => descriptor.ImplementationFactory?.Method.ReturnType.Name == "InProcessTransport");
    }

    [Fact]
    public void Keeps_the_relay_settings_of_the_host()
    {
        var services = new ServiceCollection();
        services.AddModeratoMessaging(
            messaging => messaging.UseInProcess().ConfigureRelay(relay => relay.BatchSize = 7));

        services.ReplaceModeratoMessagingTransport(messaging => messaging.UseAzureServiceBus());

        Assert.Equal(
            7,
            services.BuildServiceProvider()
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<OutboxRelayOptions>>().Value.BatchSize);
    }

    [Fact]
    public void Refuses_to_replace_a_transport_the_host_never_chose()
    {
        var services = new ServiceCollection();

        var failure = Assert.Throws<InvalidOperationException>(
            () => services.ReplaceModeratoMessagingTransport(messaging => messaging.UseAzureServiceBus()));

        Assert.Contains("AddModeratoMessaging", failure.Message, StringComparison.Ordinal);
    }
}
