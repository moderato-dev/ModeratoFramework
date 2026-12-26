using Microsoft.Extensions.Logging;
using Moderato.Files;
using Moderato.Files.Abstractions;

namespace Moderato.EntityFrameworkCore.Files;

// The variants of a picked-up image: next to the original, in the folder of the upload plus the name of the variant.
internal static partial class FileVariants
{
    public static FileUpload? UploadOf(IEnumerable<FilesUse> uses, FileRow file) =>
        uses.Where(use => use.Module == file.Module)
            .SelectMany(use => use.Uploads)
            .FirstOrDefault(upload => upload.Purpose == file.Purpose);

    public static FilePath PathOf(IFileStorage storage, FileRow file, FileVariant variant) =>
        storage.CreatePath(variant.FolderOf(file.Folder), file.Id);

    // Again is no error: a variant that is there stays. A transient storage error is thrown, so the message is retried.
    public static async Task EnsureAsync(
        IFileStorage storage,
        FileRow file,
        FileUpload upload,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        byte[]? original = null;
        foreach (var variant in upload.Variants)
        {
            var path = PathOf(storage, file, variant);
            if (await storage.OpenReadAsync(file.Container, path, cancellationToken).ConfigureAwait(false)
                is { } existing)
            {
                await existing.Stream.DisposeAsync().ConfigureAwait(false);
                continue;
            }

            original ??= await ReadAsync(storage, file, cancellationToken).ConfigureAwait(false);
            if (original is null)
                return;

            var bytes = ImageResizer.Resize(original, variant.MaxWidth, variant.MaxHeight);
            if (bytes is null)
            {
                // No variant: the screen keeps its placeholder; the file itself stays usable.
                LogNotResized(logger, file.Id, variant.Name);
                continue;
            }

            var content = new MemoryStream(bytes);
            await using (content.ConfigureAwait(false))
            {
                await storage.WriteAsync(file.Container, path, content, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public static async Task DeleteAsync(
        IFileStorage storage,
        FileRow file,
        FileUpload? upload,
        CancellationToken cancellationToken)
    {
        foreach (var variant in upload?.Variants ?? [])
        {
            await storage.DeleteAsync(file.Container, PathOf(storage, file, variant), cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static async Task<byte[]?> ReadAsync(
        IFileStorage storage,
        FileRow file,
        CancellationToken cancellationToken)
    {
        if (await storage.OpenReadAsync(file.Container, FilePath.Parse(file.Path, null), cancellationToken)
            .ConfigureAwait(false) is not { } content)
        {
            return null;
        }

        await using var stream = content.Stream.ConfigureAwait(false);
        var buffer = new MemoryStream();
        await using (buffer.ConfigureAwait(false))
        {
            await content.Stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            return buffer.ToArray();
        }
    }

    [LoggerMessage(LogLevel.Warning, "File {FileId} gives no variant '{Variant}': not an image, or too many pixels.")]
    private static partial void LogNotResized(ILogger logger, Guid fileId, string variant);
}
