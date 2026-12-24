using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;

namespace Moderato.Files.S3;

internal sealed class S3BlobStore(
    S3Accounts accounts
) : IBlobStore
{
    public bool CanCreateDownloadLinks => true;

    public async Task WriteAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken)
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
            },
            cancellationToken).ConfigureAwait(false);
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
            Protocol = client.Config.ServiceURL?.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true
                ? Protocol.HTTP
                : Protocol.HTTPS,
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentDisposition = link.ContentDisposition,
                ContentType = link.ContentType,
            },
        }).ConfigureAwait(false);
        return new Uri(url);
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

    private AmazonS3Client ClientOf(BlobLocation blob) => accounts.ClientOf(blob.Container.Account);
}
