using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;
using Moderato.Files.Abstractions;

namespace Moderato.Files.FileSystem;

internal sealed class FileSystemBlobStore(
    IOptionsMonitor<FileSystemOptions> options,
    string contentRootPath
) : IBlobStore
{
    private const int BufferSize = 81920;

    public bool CanCreateLinks => false;

    public Task WriteAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken) =>
        WriteAsync(blob, content, canReplace: true, cancellationToken);

    public async Task<bool> TryCreateAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken)
    {
        try
        {
            await WriteAsync(blob, content, canReplace: false, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (IOException) when (File.Exists(PathOf(blob)))
        {
            return false;
        }
    }

    public Task<FileContent?> OpenReadAsync(BlobLocation blob, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequireContainer(blob.Container);
        try
        {
            var file = new FileStream(
                PathOf(blob),
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read | FileShare.Delete,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            return Task.FromResult<FileContent?>(new FileContent(file, file.Length));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Task.FromResult<FileContent?>(null);
        }
    }

    public Task<Uri> CreateDownloadLinkAsync(
        BlobLocation blob,
        DownloadLink link,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException(
            "The file system has no download links; set the container's Delivery to Stream.");

    public Task<SignedUpload> CreateUploadLinkAsync(
        BlobLocation blob,
        UploadLink link,
        CancellationToken cancellationToken) =>
        throw new NotSupportedException("The file system has no upload links; upload through the app.");

    public async IAsyncEnumerable<StoredBlob> ListAsync(
        BlobContainer container,
        string prefix,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);
        RequireContainer(container);
        var directory = new DirectoryInfo(PathOf(new BlobLocation(container, prefix)));
        if (!directory.Exists)
            yield break;

        foreach (var file in directory.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = Path.GetRelativePath(PathOf(container), file.FullName).Replace(Path.DirectorySeparatorChar, '/');
            yield return new StoredBlob(key, new DateTimeOffset(file.LastWriteTimeUtc));
        }
    }

    public Task DeleteAsync(BlobLocation blob, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequireContainer(blob.Container);
        try
        {
            File.Delete(PathOf(blob));
        }
        catch (DirectoryNotFoundException)
        {
            // Never written: the same as already gone.
        }

        return Task.CompletedTask;
    }

    public Task<bool> ContainerExistsAsync(BlobContainer container, CancellationToken cancellationToken) =>
        Task.FromResult(Directory.Exists(PathOf(container)));

    public Task CreateContainerAsync(BlobContainer container, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(PathOf(container));
        return Task.CompletedTask;
    }

    private async Task WriteAsync(
        BlobLocation blob,
        Stream content,
        bool canReplace,
        CancellationToken cancellationToken)
    {
        var path = PathOf(blob);
        RequireContainer(blob.Container);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Beside the target: a move within one directory replaces the file at once, a reader never sees half of it.
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            var file = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                BufferSize,
                FileOptions.Asynchronous);
            await using (file.ConfigureAwait(false))
                await content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);

            File.Move(temporaryPath, path, overwrite: canReplace);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    // Without it a write creates the missing root silently, e.g. when the shared drive is not mounted.
    private void RequireContainer(BlobContainer container)
    {
        if (!Directory.Exists(PathOf(container)))
            throw new DirectoryNotFoundException($"File container {container} does not exist.");
    }

    private string PathOf(BlobContainer container) =>
        Path.GetFullPath(Path.Combine(options.Get(container.Account).RootPath!, container.Name), contentRootPath);

    private string PathOf(BlobLocation blob)
    {
        var container = PathOf(blob.Container);
        var path = Path.GetFullPath(blob.Key, container);
        return path.StartsWith(container + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? path
            : throw new ArgumentException($"Key '{blob.Key}' leaves its container.", nameof(blob));
    }
}
