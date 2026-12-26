using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;
using Moderato.Files.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Files;

internal sealed class FileStorage(
    IBlobStore store,
    FileContainers containers,
    IOptions<FileStorageOptions> options,
    TimeProvider time,
    ITenantContext? tenant,
    IFileScanner? scanner
) : IFileStorage
{
    public FilePath CreatePath(string folder, Guid fileId) => new(tenant?.TenantId, folder, fileId);

    public async Task WriteAsync(
        string container,
        FilePath path,
        Stream content,
        CancellationToken cancellationToken)
    {
        var blob = await LocateAsync(container, path, cancellationToken).ConfigureAwait(false);
        await store.WriteAsync(blob, content, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> TryCreateAsync(
        string container,
        FilePath path,
        Stream content,
        CancellationToken cancellationToken)
    {
        var blob = await LocateAsync(container, path, cancellationToken).ConfigureAwait(false);
        return await store.TryCreateAsync(blob, content, cancellationToken).ConfigureAwait(false);
    }

    public async Task<FileContent?> OpenReadAsync(
        string container,
        FilePath path,
        CancellationToken cancellationToken)
    {
        var blob = await LocateAsync(container, path, cancellationToken).ConfigureAwait(false);
        return await store.OpenReadAsync(blob, cancellationToken).ConfigureAwait(false);
    }

    public async Task<FileDownload> DownloadAsync(
        string container,
        FilePath path,
        FileDownloadHeaders headers,
        CancellationToken cancellationToken)
    {
        var blob = await LocateAsync(container, path, cancellationToken).ConfigureAwait(false);
        if (containers.SettingsOf(container).Delivery is FileDelivery.Redirect)
        {
            var link = new DownloadLink(
                AttachmentNamed(headers.FileName),
                headers.ContentType,
                time.GetUtcNow() + options.Value.DownloadLinkLifetime);
            var location = await store.CreateDownloadLinkAsync(blob, link, cancellationToken).ConfigureAwait(false);
            return new FileDownload(new FileRedirect(location, link.ExpiresAt));
        }

        var content = await store.OpenReadAsync(blob, cancellationToken).ConfigureAwait(false);
        return content is null ? new FileDownload(new FileMissing()) : new FileDownload(content);
    }

    public async Task<FileScanResult> ScanAsync(
        string container,
        FilePath path,
        long size,
        DateTimeOffset receivedAt,
        CancellationToken cancellationToken)
    {
        if (scanner is null)
            throw new InvalidOperationException("No file scanner: choose one in AddModeratoFiles.");

        var blob = await LocateAsync(container, path, cancellationToken).ConfigureAwait(false);
        return await scanner.ScanAsync(new ScannedFile(store, blob, size, receivedAt), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task DeleteAsync(string container, FilePath path, CancellationToken cancellationToken)
    {
        var blob = await LocateAsync(container, path, cancellationToken).ConfigureAwait(false);
        await store.DeleteAsync(blob, cancellationToken).ConfigureAwait(false);
    }

    public async Task<SignedUpload?> CreateUploadLinkAsync(
        string container,
        FilePath path,
        UploadLink link,
        CancellationToken cancellationToken)
    {
        if (!store.CanCreateLinks)
            return null;

        var blob = await LocateAsync(container, path, cancellationToken).ConfigureAwait(false);
        return await store.CreateUploadLinkAsync(blob, link, cancellationToken).ConfigureAwait(false);
    }

    public async IAsyncEnumerable<ListedFile> ListAsync(
        string container,
        string folder,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var tenantId = tenant?.TenantId;
        var location = await containers.LocateAsync(container, tenantId, cancellationToken).ConfigureAwait(false);
        var blobs = store.ListAsync(location, FilePath.PrefixOf(tenantId, folder), cancellationToken);
        await foreach (var blob in blobs.ConfigureAwait(false))
        {
            if (FilePath.TryParse(blob.Key, null, out var path) && path.TenantId == tenantId && path.Folder == folder)
                yield return new ListedFile(path, blob.LastModified);
        }
    }

    public async IAsyncEnumerable<ListedFile> ListFoldersAsync(
        string container,
        string folderPrefix,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var tenantId = tenant?.TenantId;
        var location = await containers.LocateAsync(container, tenantId, cancellationToken).ConfigureAwait(false);
        var prefix = tenantId is { } id ? $"{id}/{folderPrefix}" : folderPrefix;
        await foreach (var blob in store.ListAsync(location, prefix, cancellationToken).ConfigureAwait(false))
        {
            if (FilePath.TryParse(blob.Key, null, out var path)
                && path.TenantId == tenantId
                && path.Folder.StartsWith(folderPrefix, StringComparison.Ordinal))
            {
                yield return new ListedFile(path, blob.LastModified);
            }
        }
    }

    private async Task<BlobLocation> LocateAsync(
        string container,
        FilePath path,
        CancellationToken cancellationToken)
    {
        if (path.TenantId != tenant?.TenantId)
        {
            throw new InvalidOperationException(
                $"File {path.FileId} belongs to {Describe(path.TenantId)}, but this scope to "
                + $"{Describe(tenant?.TenantId)}; files never cross tenants.");
        }

        return new BlobLocation(
            await containers.LocateAsync(container, path.TenantId, cancellationToken).ConfigureAwait(false),
            path.ToString());
    }

    private static string Describe(MultiTenancy.Primitives.TenantId? tenantId) =>
        tenantId is { } id ? $"tenant {id}" : "no tenant";

    private static string AttachmentNamed(string fileName)
    {
        // Old clients read the ASCII name, all others FileNameStar; a quote or control character would end the header.
        var ascii = string.Concat(fileName.Select(c => c is >= ' ' and <= '~' and not ('"' or '\\') ? c : '_'));
        return new ContentDispositionHeaderValue("attachment")
        {
            FileName = $"\"{ascii}\"",
            FileNameStar = fileName,
        }.ToString();
    }
}
