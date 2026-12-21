using System.Text;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.AzureServiceBus.Tests.Fixtures;
using Testcontainers.MsSql;

namespace Moderato.Messaging.AzureServiceBus.Tests.Emulator;

public sealed record LedgerEntryPosted(int EntryId) : IIntegrationEvent<LedgerEntryPosted>
{
    public static string MessageType => ServiceBusEmulator.LedgerType;
}

/// <summary>
/// The tests that share one emulator: they run one after another (the emulator is meant for sequential tests).
/// </summary>
[CollectionDefinition(Name)]
public sealed class ServiceBusEmulatorGroup : ICollectionFixture<ServiceBusEmulator>
{
    public const string Name = "Service Bus emulator";
}

/// <summary>
/// The official Service Bus emulator with its SQL Server companion on a private Docker network, started once per test
/// run and removed after. It starts from a <c>Config.json</c> generated from <see cref="StaticRegistry"/> (proves the
/// emulator config generator); the contract hosts provision their own topology through the administration client.
/// </summary>
public sealed class ServiceBusEmulator : IAsyncLifetime
{
    public const string Image = "mcr.microsoft.com/azure-messaging/servicebus-emulator:2.0.1";
    public const string SqlImage = "mcr.microsoft.com/mssql/server:2022-latest";
    public const string LedgerType = "ledger.entry-posted.v1";

    private const ushort AmqpPort = 5672;
    private const ushort ManagementPort = 5300;
    private const string Key =
        "SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";

    private readonly INetwork _network = new NetworkBuilder().Build();
    private MsSqlContainer? _sql;
    private IContainer? _emulator;

    /// <summary>
    /// ledger publishes LedgerEntryPosted; reporting consumes it. Declared through Config.json, not provisioned.
    /// </summary>
    public static IMessagingRegistry StaticRegistry() => Registries.Of(services => services
        .AddMessaging("ledger", m => m.Publishes<LedgerEntryPosted>())
        .AddMessaging("reporting", m => m.On<LedgerEntryPosted>().HandleWith<LedgerHandler>()));

    public static ServiceBusTopology StaticTopology { get; } = ServiceBusTopology.FromRegistry(
        StaticRegistry(),
        new ServiceBusTopologySettings
        {
            MessageTimeToLive = TimeSpan.FromHours(1),
            DuplicateDetectionWindow = TimeSpan.FromMinutes(5)
        });

    public string ConnectionString =>
        $"Endpoint=sb://{Emulator.Hostname}:{Emulator.GetMappedPublicPort(AmqpPort)};{Key}";

    public string AdministrationConnectionString =>
        $"Endpoint=sb://{Emulator.Hostname}:{Emulator.GetMappedPublicPort(ManagementPort)};{Key}";

    private IContainer Emulator => _emulator ?? throw new InvalidOperationException("The emulator has not started.");

    public async ValueTask InitializeAsync()
    {
        await _network.CreateAsync();
        var password = $"Sb-{Guid.NewGuid():N}!1";
        _sql = new MsSqlBuilder(
            SqlImage).WithNetwork(_network).WithNetworkAliases("mssql").WithPassword(password).Build();
        await _sql.StartAsync();
        _emulator = new ContainerBuilder(Image)
            .WithNetwork(_network)
            .WithEnvironment("SQL_SERVER", "mssql")
            .WithEnvironment("MSSQL_SA_PASSWORD", password)
            .WithEnvironment("ACCEPT_EULA", "Y")
            .WithResourceMapping(
                Encoding.UTF8.GetBytes(StaticTopology.ToEmulatorConfig()),
                FilePath.Of("/ServiceBus_Emulator/ConfigFiles/Config.json"))
            .WithPortBinding(AmqpPort, assignRandomHostPort: true)
            .WithPortBinding(ManagementPort, assignRandomHostPort: true)
            .WithWaitStrategy(
                Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                    request => request.ForPort(ManagementPort).ForPath("/health")))
            .Build();
        await _emulator.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_emulator is not null)
        {
            await _emulator.DisposeAsync();
        }

        if (_sql is not null)
        {
            await _sql.DisposeAsync();
        }

        await _network.DisposeAsync();
    }

    public ServiceBusAdministrationClient Administration() => new(AdministrationConnectionString);

    public ServiceBusClient Client() => new(ConnectionString);

    /// <summary>
    /// Deletes the topics of <paramref name="topology"/> (with their subscriptions and messages): every contract host
    /// starts empty.
    /// </summary>
    public async Task ResetAsync(ServiceBusTopology topology, CancellationToken cancellationToken)
    {
        var administration = Administration();
        foreach (var topic in topology.Topics)
        {
            if (await administration.TopicExistsAsync(topic.Name, cancellationToken))
            {
                await administration.DeleteTopicAsync(topic.Name, cancellationToken);
            }
        }
    }
}

/// <summary>Records the ledger entries the reporting module handles.</summary>
public sealed class LedgerProbe
{
    private readonly TaskCompletionSource<(LedgerEntryPosted Entry, MessageContext Context)> _handled = new(
        TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<(LedgerEntryPosted Entry, MessageContext Context)> Handled => _handled.Task;

    public void Record(LedgerEntryPosted entry, MessageContext context) => _handled.TrySetResult((entry, context));
}

public sealed class LedgerHandler(
    LedgerProbe probe
) : IIntegrationEventHandler<LedgerEntryPosted>
{
    public Task<MessageOutcome> HandleAsync(
        LedgerEntryPosted integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        probe.Record(integrationEvent, context);
        return Task.FromResult(MessageOutcome.Handled);
    }
}
