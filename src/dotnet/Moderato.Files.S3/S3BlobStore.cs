using System.Net;
using System.Runtime.CompilerServices;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using Moderato.Files.Abstractions;

namespace Moderato.Files.S3;

internal sealed class S3BlobStore(
    S3Accounts accounts
) : IBlobStore
{
    // "If-None-Match: *": only when there is no object yet.
    private const string AnyVersion = "*";

    public bool CanCreateLinks => true;

    public Task WriteAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken) =>
        UploadAsync(blob, content, ifNoneMatch: null, cancellationToken);

    public async Task<bool> TryCreateAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken)
    {
        try
        {
            await UploadAsync(blob, content, AnyVersion, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (AmazonS3Exception exception) when (
            exception.ErrorCode is "PreconditionFailed" or "ConditionalRequestConflict")
        {
            return false;
        }
    }

    public async Task<FileContent?> OpenReadAsync(BlobLocation blob, CancellationToken cancellationToken)
    {
        try
        {
            var response = await ClientOf(blob)
                .GetObjectAsync(blob.Container.Name, blob.Key, cancellationToken).ConfigureAwait(false);
            return new FileContent(response.ResponseStream, response.ContentLength);
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode == "NoSuchKey")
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
        var url = await client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = blob.Container.Name,
            Key = blob.Key,
            Verb = HttpVerb.GET,
            Expires = link.ExpiresAt.UtcDateTime,
            Protocol = ProtocolOf(client),
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentDisposition = link.ContentDisposition,
                ContentType = link.ContentType,
            },
        }).ConfigureAwait(false);
        return new Uri(url);
    }

    public async Task<SignedUpload> CreateUploadLinkAsync(
        BlobLocation blob,
        UploadLink link,
        CancellationToken cancellationToken)
    {
        var client = ClientOf(blob);
        var request = new GetPreSignedUrlRequest
        {
            BucketName = blob.Container.Name,
            Key = blob.Key,
            Verb = HttpVerb.PUT,
            Expires = link.ExpiresAt.UtcDateTime,
            Protocol = ProtocolOf(client),
            ContentType = link.ContentType,
        };
        request.Headers.ContentLength = link.Length;
        request.Headers["If-None-Match"] = AnyVersion;
        var url = await client.GetPreSignedURLAsync(request).ConfigureAwait(false);
        return new SignedUpload(
            new Uri(url),
            new Dictionary<string, string>
            {
                ["Content-Type"] = link.ContentType,
                ["If-None-Match"] = AnyVersion,
            });
    }

    public async IAsyncEnumerable<StoredBlob> ListAsync(
        BlobContainer container,
        string prefix,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var request = new ListObjectsV2Request { BucketName = container.Name, Prefix = prefix };
        ListObjectsV2Response page;
        do
        {
            page = await accounts.ClientOf(container.Account)
                .ListObjectsV2Async(request, cancellationToken).ConfigureAwait(false);
            foreach (var item in page.S3Objects ?? [])
            {
                yield return new StoredBlob(
                    item.Key,
                    item.LastModified is { } modified
                        ? new DateTimeOffset(modified.ToUniversalTime())
                        : DateTimeOffset.MaxValue);
            }

            request.ContinuationToken = page.NextContinuationToken;
        }
        while (page.IsTruncated == true);
    }

    public Task DeleteAsync(BlobLocation blob, CancellationToken cancellationToken) =>
        ClientOf(blob).DeleteObjectAsync(blob.Container.Name, blob.Key, cancellationToken);

    public async Task<bool> ContainerExistsAsync(BlobContainer container, CancellationToken cancellationToken)
    {
        try
        {
            await accounts.ClientOf(container.Account)
                .HeadBucketAsync(new HeadBucketRequest { BucketName = container.Name }, cancellationToken)
                .ConfigureAwait(false);
            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task CreateContainerAsync(BlobContainer container, CancellationToken cancellationToken)
    {
        // Asked first: a bucket that exists in another AWS account must fail, not count as ours.
        if (await ContainerExistsAsync(container, cancellationToken).ConfigureAwait(false))
            return;

        try
        {
            await accounts.ClientOf(container.Account)
                .PutBucketAsync(container.Name, cancellationToken).ConfigureAwait(false);
        }
        catch (BucketAlreadyOwnedByYouException)
        {
            // Another instance of the app created it meanwhile.
        }
    }

    private async Task UploadAsync(
        BlobLocation blob,
        Stream content,
        string? ifNoneMatch,
        CancellationToken cancellationToken)
    {
        // Not PutObject: that needs the length up front, which an upload stream does not have.
        using var transfer = new TransferUtility(ClientOf(blob));
        await transfer.UploadAsync(
            new TransferUtilityUploadRequest
            {
                BucketName = blob.Container.Name,
                Key = blob.Key,
                InputStream = content,
                AutoCloseStream = false,
                AutoResetStreamPosition = false,
                IfNoneMatch = ifNoneMatch,
            },
            cancellationToken).ConfigureAwait(false);
    }

    private static Protocol ProtocolOf(AmazonS3Client client) =>
        client.Config.ServiceURL?.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true
            ? Protocol.HTTP
            : Protocol.HTTPS;

    private AmazonS3Client ClientOf(BlobLocation blob) => accounts.ClientOf(blob.Container.Account);
}
