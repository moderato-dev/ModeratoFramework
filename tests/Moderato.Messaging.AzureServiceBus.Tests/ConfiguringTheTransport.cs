using Azure.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Messaging.AzureServiceBus.Tests.Fixtures;
using Moderato.Messaging.InProcess;

namespace Moderato.Messaging.AzureServiceBus.Tests;

public sealed class ConfiguringTheTransport : IDisposable
{
    private const string EmulatorConnectionString = "Endpoint=sb://localhost;"
        + "SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";

    private readonly List<IHost> _hosts = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _hosts.ForEach(host => host.Dispose());

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void Tells_whether_this_host_receives_its_subscriptions(string isReceivingEnabled, bool isReceiving)
    {
        var services = Services(new Dictionary<string, string?>
        {
            ["Moderato:Messaging:AzureServiceBus:ConnectionStringName"] = "servicebus",
            ["ConnectionStrings:servicebus"] = EmulatorConnectionString,
            ["Moderato:Messaging:AzureServiceBus:IsReceivingEnabled"] = isReceivingEnabled,
        });

        Assert.Equal(isReceiving, services.GetRequiredService<MessageReceiving>().IsEnabled);
    }

    [Fact]
    public void Binds_the_options_from_their_configuration_section()
    {
        var options = Options(new Dictionary<string, string?>
        {
            ["Moderato:Messaging:AzureServiceBus:ConnectionStringName"] = "servicebus",
            ["Moderato:Messaging:AzureServiceBus:AdministrationConnectionStringName"] = "servicebus-admin",
            ["Moderato:Messaging:AzureServiceBus:MaxConcurrentSessions"] = "4",
            ["Moderato:Messaging:AzureServiceBus:PrefetchCount"] = "10",
            ["Moderato:Messaging:AzureServiceBus:SessionIdleTimeout"] = "00:00:02",
            ["Moderato:Messaging:AzureServiceBus:MaxAutoLockRenewalDuration"] = "00:10:00",
            ["Moderato:Messaging:AzureServiceBus:RetryBaseDelay"] = "00:00:00.500",
            ["Moderato:Messaging:AzureServiceBus:RetryMaxDelay"] = "00:00:30",
            ["Moderato:Messaging:AzureServiceBus:IsProvisioningEnabled"] = "true",
            ["Moderato:Messaging:AzureServiceBus:IsReceivingEnabled"] = "false",
            ["Moderato:Messaging:AzureServiceBus:Topology:MaxDeliveryCount"] = "5",
            ["Moderato:Messaging:AzureServiceBus:Topology:LockDuration"] = "00:00:30",
            ["Moderato:Messaging:AzureServiceBus:Topology:DuplicateDetectionWindow"] = "01:00:00",
            ["Moderato:Messaging:AzureServiceBus:Topology:MessageTimeToLive"] = "7.00:00:00",
        });

        Assert.Equal(
            (
                "servicebus",
                "servicebus-admin",
                4,
                10,
                TimeSpan.FromSeconds(2),
                TimeSpan.FromMinutes(10),
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromSeconds(30),
                true),
            (
                options.ConnectionStringName,
                options.AdministrationConnectionStringName,
                options.MaxConcurrentSessions,
                options.PrefetchCount,
                options.SessionIdleTimeout,
                options.MaxAutoLockRenewalDuration,
                options.RetryBaseDelay,
                options.RetryMaxDelay,
                options.IsProvisioningEnabled));
        Assert.False(options.IsReceivingEnabled);
        Assert.Equal(
            (5, TimeSpan.FromSeconds(30), TimeSpan.FromHours(1), TimeSpan.FromDays(7)),
            (
                options.Topology.MaxDeliveryCount,
                options.Topology.LockDuration,
                options.Topology.DuplicateDetectionWindow,
                options.Topology.MessageTimeToLive));
    }

    [Fact]
    public void Lets_code_change_the_options_after_binding()
    {
        var options = Options(
            new Dictionary<string, string?>
            {
                ["Moderato:Messaging:AzureServiceBus:ConnectionStringName"] = "servicebus",
                ["Moderato:Messaging:AzureServiceBus:MaxConcurrentSessions"] = "4"
            },
            options => options.MaxConcurrentSessions = 2);

        Assert.Equal(2, options.MaxConcurrentSessions);
    }

    [Fact]
    public async Task Fails_on_start_without_a_connection_string_name_or_a_namespace()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync(_ => { }));

        Assert.Contains("ConnectionStringName", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fails_on_start_with_both_a_connection_string_name_and_a_namespace()
    {
        await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync(options =>
        {
            options.ConnectionStringName = "servicebus";
            options.FullyQualifiedNamespace = "sbns-shop-dev.servicebus.windows.net";
        }));
    }

    [Fact]
    public async Task Fails_on_start_when_the_backoff_before_abandoning_outlasts_the_lock_renewal()
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync(options =>
        {
            options.ConnectionStringName = "servicebus";
            options.RetryMaxDelay = TimeSpan.FromMinutes(10);
            options.MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(5);
        }));

        Assert.Contains("RetryMaxDelay", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fails_on_start_when_the_named_connection_string_is_missing()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => StartAsync(options => options.ConnectionStringName = "missing"));

        Assert.Contains("ConnectionStrings:missing", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fails_on_start_for_a_namespace_without_a_token_credential()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => StartAsync(options => options.FullyQualifiedNamespace = "sbns-shop-dev.servicebus.windows.net"));

        Assert.Contains("TokenCredential", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Connects_with_the_named_connection_string()
    {
        var services = Services(
            new Dictionary<string, string?> { ["ConnectionStrings:servicebus"] = EmulatorConnectionString },
            options => options.ConnectionStringName = "servicebus");

        Assert.Equal("localhost", services.GetRequiredService<ServiceBusConnection>().Client.FullyQualifiedNamespace);
    }

    [Fact]
    public void Connects_to_the_namespace_with_the_token_credential_registered_in_the_host()
    {
        var services = Services(
            [],
            options => options.FullyQualifiedNamespace = "sbns-shop-dev.servicebus.windows.net",
            services => services.AddSingleton<TokenCredential>(new NoTokenCredential()));

        Assert.Equal(
            "sbns-shop-dev.servicebus.windows.net",
            services.GetRequiredService<ServiceBusConnection>().Client.FullyQualifiedNamespace);
    }

    [Fact]
    public void Uses_azure_service_bus_as_the_hosts_one_transport()
    {
        var services = Services(
            new Dictionary<string, string?> { ["ConnectionStrings:servicebus"] = EmulatorConnectionString },
            options => options.ConnectionStringName = "servicebus");

        Assert.IsType<ServiceBusTransport>(services.GetRequiredService<IMessageTransport>());
    }

    [Fact]
    public void Registers_the_topology_of_the_hosts_registry_with_the_configured_settings()
    {
        var services = Services(
            new Dictionary<string, string?> { ["Moderato:Messaging:AzureServiceBus:Topology:MaxDeliveryCount"] = "3" },
            options => options.ConnectionStringName = "servicebus",
            services => services.AddMessaging("shipping", m => m.On<OrderPaid>().HandleWith<IgnoreHandler>()));

        var topology = services.GetRequiredService<ServiceBusTopology>();

        Assert.Equal("shipping.orders.order-paid.v1", Assert.Single(topology.Subscriptions).Subscription);
        Assert.Equal(3, topology.Settings.MaxDeliveryCount);
    }

    [Fact]
    public async Task Stopping_the_processors_twice_at_once_and_again_after_the_host_was_disposed_is_clean()
    {
        // No subscriptions and no provisioning: the host starts without reaching a namespace.
        var host = Build(
            new() { ["ConnectionStrings:servicebus"] = EmulatorConnectionString },
            options => options.ConnectionStringName = "servicebus",
            null);
        await host.StartAsync(Token);
        var hosted = host.Services.GetServices<IHostedService>().ToList();

        await Task.WhenAll(
            hosted.Select(service => service.StopAsync(Token)).Concat(
                hosted.Select(service => service.StopAsync(Token))));
        host.Dispose();
        _hosts.Remove(host);

        foreach (var service in hosted)
            await service.StopAsync(new CancellationToken(canceled: true));
        Assert.Contains(hosted, service => service is ServiceBusProcessorHost);
    }

    [Fact]
    public void Receives_by_default() => Assert.True(new AzureServiceBusOptions().IsReceivingEnabled);

    [Fact]
    public async Task A_host_that_only_sends_starts_no_processor_for_the_subscriptions_of_its_modules()
    {
        // A web host whose worker host receives: it publishes through the outbox, the worker handles the subscriptions.
        var host = Build(
            new() { ["ConnectionStrings:servicebus"] = EmulatorConnectionString },
            options => (options.ConnectionStringName, options.IsReceivingEnabled) = ("servicebus", false),
            services => services.AddMessaging(
                "shipping",
                m => m.On<OrderPaid>().HandleWith<IgnoreHandler>().UseInMemoryStores()));

        await host.StartAsync(Token);

        Assert.Equal(
            0,
            host.Services.GetServices<IHostedService>().OfType<ServiceBusProcessorHost>().Single().ProcessorCount);
        await host.StopAsync(Token);
    }

    private AzureServiceBusOptions Options(
        Dictionary<string, string?> settings,
        Action<AzureServiceBusOptions>? configure = null) =>
        Services(settings, configure).GetRequiredService<IOptions<AzureServiceBusOptions>>().Value;

    private IServiceProvider Services(
        Dictionary<string, string?> settings,
        Action<AzureServiceBusOptions>? configure = null,
        Action<IServiceCollection>? services = null)
    {
        var host = Build(settings, configure, services);
        return host.Services;
    }

    private async Task StartAsync(Action<AzureServiceBusOptions> configure)
    {
        var host = Build([], configure, null);
        await host.StartAsync(Token);
        await host.StopAsync(Token);
    }

    private IHost Build(
        Dictionary<string, string?> settings,
        Action<AzureServiceBusOptions>? configure,
        Action<IServiceCollection>? services)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        services?.Invoke(builder.Services);
        builder.AddModeratoMessaging(
            m => m.UseAzureServiceBus(configure).ConfigureRelay(options => options.IsEnabled = false));
        var host = builder.Build();
        _hosts.Add(host);
        return host;
    }

    private sealed class NoTokenCredential : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public override ValueTask<AccessToken> GetTokenAsync(
            TokenRequestContext requestContext,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
