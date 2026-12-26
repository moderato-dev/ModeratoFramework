using Azure.Core;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Moderato.Messaging.AzureServiceBus;

// One client per host: senders and processors share one AMQP connection.
internal sealed class ServiceBusConnection(
    IOptions<AzureServiceBusOptions> options,
    IConfiguration? configuration,
    TokenCredential? hostCredential
) : IAsyncDisposable
{
    // The emulator refuses more than 199 links on a connection; the rest is for senders and dead letters.
    private const int EmulatorSessions = 150;

    private readonly Lock _lock = new();
    private ServiceBusClient? _client;

    public ServiceBusClient Client
    {
        get
        {
            lock (_lock)
            {
                return _client ??= CreateClient();
            }
        }
    }

    public int SessionsPerSubscription(int subscriptions)
    {
        var settings = options.Value;
        return IsEmulator(settings)
            ? Math.Clamp(EmulatorSessions / Math.Max(subscriptions, 1), 1, settings.MaxConcurrentSessions)
            : settings.MaxConcurrentSessions;
    }

    public ServiceBusAdministrationClient CreateAdministrationClient()
    {
        var settings = options.Value;
        return settings.FullyQualifiedNamespace is { Length: > 0 } fullyQualifiedNamespace
            ? new ServiceBusAdministrationClient(fullyQualifiedNamespace, Credential(settings))
            : new ServiceBusAdministrationClient(
                ConnectionString(settings.AdministrationConnectionStringName ?? settings.ConnectionStringName!));
    }

    public async ValueTask DisposeAsync()
    {
        ServiceBusClient? client;
        lock (_lock)
        {
            client = _client;
            _client = null;
        }

        if (client is not null)
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }

    private ServiceBusClient CreateClient()
    {
        var settings = options.Value;
        return settings.FullyQualifiedNamespace is { Length: > 0 } fullyQualifiedNamespace
            ? new ServiceBusClient(fullyQualifiedNamespace, Credential(settings))
            : new ServiceBusClient(ConnectionString(settings.ConnectionStringName!));
    }

    private bool IsEmulator(AzureServiceBusOptions settings) =>
        settings.ConnectionStringName is { Length: > 0 } name
        && ConnectionString(name).Contains("UseDevelopmentEmulator=true", StringComparison.OrdinalIgnoreCase);

    private TokenCredential Credential(AzureServiceBusOptions settings) =>
        settings.Credential ?? hostCredential ?? throw new InvalidOperationException(
            $"Service Bus namespace {settings.FullyQualifiedNamespace} needs a TokenCredential: set "
            + $"{nameof(AzureServiceBusOptions)}.{nameof(AzureServiceBusOptions.Credential)} "
            + "or register one in the host (e.g. a ManagedIdentityCredential from Azure.Identity).");

    private string ConnectionString(string name) =>
        configuration?.GetConnectionString(name) is { Length: > 0 } connectionString
            ? connectionString
            : throw new InvalidOperationException(
                $"The Service Bus connection string 'ConnectionStrings:{name}' is missing (user secrets, environment "
                + "or appsettings).");
}
