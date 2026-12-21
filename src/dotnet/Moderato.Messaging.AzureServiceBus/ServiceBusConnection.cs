using Azure.Core;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// The host's one <see cref="ServiceBusClient"/> (one AMQP connection, shared by senders and processors), created on
/// first use from the options: a named connection string or the namespace with a token credential. Never logs or stores
/// the secret.
/// </summary>
internal sealed class ServiceBusConnection(
    IOptions<AzureServiceBusOptions> options,
    IConfiguration? configuration,
    TokenCredential? hostCredential
) : IAsyncDisposable
{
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
