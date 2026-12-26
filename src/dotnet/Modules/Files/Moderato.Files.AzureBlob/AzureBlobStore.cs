using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Moderato.Files.Abstractions;

namespace Moderato.Files.AzureBlob;

internal sealed class AzureBlobStore(
    AzureBlobAccounts accounts,
    TimeProvider time
) : IBlobStore
{
    private static readonly TimeSpan DelegationKeyLifetime = TimeSpan.FromHours(4);
    private readonly ConcurrentDictionary<string, UserDelegationKey> _delegationKeys = new(StringComparer.Ordinal);

    public bool CanCreateLinks => true;

    public async Task WriteAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken) =>
        await ClientOf(blob).UploadAsync(content, new BlobUploadOptions(), cancellationToken).ConfigureAwait(false);

    public async Task<bool> TryCreateAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken)
    {
        var options = new BlobUploadOptions { Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All } };
        try
        {
            await ClientOf(blob).UploadAsync(content, options, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (RequestFailedException exception) when (
            exception.ErrorCode == BlobErrorCode.BlobAlreadyExists
            || exception.ErrorCode == BlobErrorCode.ConditionNotMet)
        {
            return false;
        }
    }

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
        var sas = new BlobSasBuilder(BlobSasPermissions.Read, link.ExpiresAt)
        {
            ContentDisposition = link.ContentDisposition,
            ContentType = link.ContentType,
        };
        return await SignAsync(blob, sas, cancellationToken).ConfigureAwait(false);
    }

    public async Task<SignedUpload> CreateUploadLinkAsync(
        BlobLocation blob,
        UploadLink link,
        CancellationToken cancellationToken)
    {
        // Create, not Write: the link cannot replace a blob that is already there.
        var sas = new BlobSasBuilder(BlobSasPermissions.Create, link.ExpiresAt);
        var location = await SignAsync(blob, sas, cancellationToken).ConfigureAwait(false);
        return new SignedUpload(
            location,
            new Dictionary<string, string> { ["x-ms-blob-type"] = "BlockBlob", ["Content-Type"] = link.ContentType });
    }

    public async IAsyncEnumerable<StoredBlob> ListAsync(
        BlobContainer container,
        string prefix,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var blobs = ClientOf(container)
            .GetBlobsAsync(new GetBlobsOptions { Prefix = prefix }, cancellationToken);
        await foreach (var blob in blobs.ConfigureAwait(false))
            yield return new StoredBlob(blob.Name, blob.Properties.LastModified ?? DateTimeOffset.MaxValue);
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

    private async Task<Uri> SignAsync(BlobLocation blob, BlobSasBuilder sas, CancellationToken cancellationToken)
    {
        var client = ClientOf(blob);
        sas.BlobContainerName = client.BlobContainerName;
        sas.BlobName = client.Name;
        sas.Resource = "b";
        sas.Protocol = client.Uri.Scheme == Uri.UriSchemeHttps ? SasProtocol.Https : SasProtocol.HttpsAndHttp;
        if (client.CanGenerateSasUri)
            return client.GenerateSasUri(sas);

        var key = await DelegationKeyAsync(blob.Container.Account, sas.ExpiresOn, cancellationToken)
            .ConfigureAwait(false);
        return client.GenerateUserDelegationSasUri(sas, key);
    }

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
