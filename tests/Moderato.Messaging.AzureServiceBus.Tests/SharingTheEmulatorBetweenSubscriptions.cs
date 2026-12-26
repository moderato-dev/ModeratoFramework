using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Moderato.Messaging.AzureServiceBus.Tests;

public sealed class SharingTheEmulatorBetweenSubscriptions
{
    private const string Azure = "Endpoint=sb://sbns-shop-dev.servicebus.windows.net;"
        + "SharedAccessKeyName=none;SharedAccessKey=none";
    private const string Emulator = "Endpoint=sb://localhost;"
        + "SharedAccessKeyName=none;SharedAccessKey=none;UseDevelopmentEmulator=true;";

    [Theory]
    [InlineData(1, 8)]
    [InlineData(18, 8)]
    [InlineData(25, 6)]
    [InlineData(400, 1)]
    public async Task Many_subscriptions_get_fewer_sessions_each_on_the_emulator(int subscriptions, int sessions) =>
        Assert.Equal(sessions, await SessionsPerSubscriptionAsync(Emulator, subscriptions));

    [Fact]
    public async Task Azure_always_gets_the_configured_sessions() =>
        Assert.Equal(8, await SessionsPerSubscriptionAsync(Azure, subscriptions: 400));

    private static async Task<int> SessionsPerSubscriptionAsync(string connectionString, int subscriptions)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:servicebus", connectionString)])
            .Build();
        var options = Options.Create(new AzureServiceBusOptions { ConnectionStringName = "servicebus" });
        await using var connection = new ServiceBusConnection(options, configuration, hostCredential: null);
        return connection.SessionsPerSubscription(subscriptions);
    }
}
