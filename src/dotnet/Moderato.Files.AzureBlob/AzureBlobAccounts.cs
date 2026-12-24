using System.Collections.Concurrent;
using Azure.Core;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Moderato.Files.AzureBlob;

// One client per storage account: the SDK shares its connections.
internal sealed class AzureBlobAccounts(
    IOptionsMonitor<AzureBlobOptions> options,
    IConfiguration configuration,
    TokenCredential? hostCredential,
    BlobClientOptions? clientOptions = null
)
{
    private readonly ConcurrentDictionary<string, BlobServiceClient> _clients = new(StringComparer.Ordinal);

    public BlobServiceClient ClientOf(string? account) =>
        _clients.GetOrAdd(account ?? Options.DefaultName, name => CreateClient(options.Get(name)));

    private BlobServiceClient CreateClient(AzureBlobOptions account)
    {
        if (account.ServiceUri is { } serviceUri)
        {
            return new BlobServiceClient(
                serviceUri,
                account.Credential ?? hostCredential ?? throw new InvalidOperationException(
                    $"Storage account {serviceUri} needs a TokenCredential: set "
                    + $"{nameof(AzureBlobOptions)}.{nameof(AzureBlobOptions.Credential)} or register one in the host "
                    + "(e.g. a ManagedIdentityCredential from Azure.Identity)."),
                clientOptions);
        }

        return new BlobServiceClient(
            configuration.GetConnectionString(account.ConnectionStringName!) is { Length: > 0 } connectionString
                ? connectionString
                : throw new InvalidOperationException(
                    $"The storage connection string 'ConnectionStrings:{account.ConnectionStringName}' is missing "
                    + "(user secrets, environment or appsettings)."));
    }
}
