using System.Collections.Concurrent;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;

namespace Moderato.Files.AzureBlob;

internal sealed class AzureBlobStore(
    AzureBlobAccounts accounts,
    TimeProvider time
) : IBlobStore
{
    private static readonly TimeSpan DelegationKeyLifetime = TimeSpan.FromHours(4);
    private readonly ConcurrentDictionary<string, UserDelegationKey> _delegationKeys = new(StringComparer.Ordinal);

    public bool CanCreateDownloadLinks => true;

    public async Task WriteAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken) =>
        await ClientOf(blob).UploadAsync(content, new BlobUploadOptions(), cancellationToken).ConfigureAwait(false);

    public async Task<FileContent?> OpenReadAsync(BlobLocation blob, CancellationToken cancellationToken)
    {
        try
        {
            var response = await ClientOf(blob)
                .DownloadStreamingAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            return new FileContent(response.Value.Content, response.Value.Details.ContentLength);
        }
        catch (RequestFailedException exception) when (exception.ErrorCode == BlobErrorCode.BlobNotFound)
        {
            return null;
        }
    }

    public async Task<Uri> CreateDownloadLinkAsync(
        BlobLocation blob,
        DownloadLink link,
        CancellationToken cancellationToken)
    {
        var client = ClientOf(blob);
        var sas = new BlobSasBuilder(BlobSasPermissions.Read, link.ExpiresAt)
        {
            BlobContainerName = client.BlobContainerName,
            BlobName = client.Name,
            Resource = "b",
            ContentDisposition = link.ContentDisposition,
            ContentType = link.ContentType,
            Protocol = client.Uri.Scheme == Uri.UriSchemeHttps ? SasProtocol.Https : SasProtocol.HttpsAndHttp,
        };
        if (client.CanGenerateSasUri)
            return client.GenerateSasUri(sas);

        var key = await DelegationKeyAsync(blob.Container.Account, link.ExpiresAt, cancellationToken)
            .ConfigureAwait(false);
        return client.GenerateUserDelegationSasUri(sas, key);
    }

    public async Task DeleteAsync(BlobLocation blob, CancellationToken cancellationToken) =>
        await ClientOf(blob)
            .DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

    public async Task<bool> ContainerExistsAsync(BlobContainer container, CancellationToken cancellationToken) =>
        await ClientOf(container).ExistsAsync(cancellationToken).ConfigureAwait(false);

    public async Task CreateContainerAsync(BlobContainer container, CancellationToken cancellationToken) =>
        await ClientOf(container)
            .CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

    private BlobContainerClient ClientOf(BlobContainer container) =>
        accounts.ClientOf(container.Account).GetBlobContainerClient(container.Name);

    private BlobClient ClientOf(BlobLocation blob) => ClientOf(blob.Container).GetBlobClient(blob.Key);

    // With a managed identity a link is signed with a key Azure hands out: one request per few hours, not per link.
    private async Task<UserDelegationKey> DelegationKeyAsync(
        string? account,
        DateTimeOffset linkExpiresAt,
        CancellationToken cancellationToken)
    {
        var name = account ?? string.Empty;
        if (_delegationKeys.TryGetValue(name, out var known) && known.SignedExpiresOn > linkExpiresAt)
            return known;

        var response = await accounts.ClientOf(account)
            .GetUserDelegationKeyAsync(
                startsOn: null,
                time.GetUtcNow() + DelegationKeyLifetime,
                cancellationToken).ConfigureAwait(false);
        return _delegationKeys[name] = response.Value;
    }
}
