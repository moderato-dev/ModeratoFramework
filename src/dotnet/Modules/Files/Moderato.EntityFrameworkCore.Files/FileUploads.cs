using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moderato.Context;
using Moderato.Files;
using Moderato.Files.Abstractions;
using Moderato.Results;

namespace Moderato.EntityFrameworkCore.Files;

internal sealed class FileUploads(
    FilesUse use,
    FileRecords records,
    IFileStorage storage,
    ICurrentUser user,
    IOptions<FileUploadOptions> options,
    FileScanSignal scans,
    TimeProvider time
) : IFileUploads
{
    private readonly FileUploadOptions _options = options.Value;

    private string UserId => user.UserId ?? throw new InvalidOperationException(
        "An upload needs a signed-in user: add RequireAuthorization to MapFileUpload.");

    public async Task<Result<StartedUpload, FileUploadStartError>> StartAsync(
        FileUpload upload,
        string fileName,
        long size,
        CancellationToken cancellationToken)
    {
        use.EnsureUpload(upload);
        var userId = UserId;
        if (FindProblem(upload, fileName, size) is { } problem)
            return problem;

        var now = time.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var path = storage.CreatePath(upload.Folder, id);
        var type = TypeOf(upload, fileName)!;
        var expiresAt = now + _options.UploadLifetime;
        var link = upload.Transfer is FileTransfer.DirectToStorage
            ? await storage.CreateUploadLinkAsync(
                FileUploadOptions.ZoneContainer,
                path,
                new UploadLink(type.ContentType, size, expiresAt),
                cancellationToken).ConfigureAwait(false)
            : null;
        records.Db.Add(new FileRow
        {
            Id = id,
            TenantId = records.TenantId,
            Module = use.Module,
            Purpose = upload.Purpose,
            Container = upload.Container,
            Folder = upload.Folder,
            Path = path.ToString(),
            Name = fileName,
            ContentType = type.ContentType,
            Size = size,
            State = FileState.Pending,
            UploadedBy = userId,
            StartedAt = now,
            UploadExpiresAt = expiresAt,
        });
        await records.Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new StartedUpload(id, expiresAt, link);
    }

    [SuppressMessage("Design", "CA1031", Justification = "An SDK may wrap the exception of the stream it reads.")]
    public async Task<Result<StoredFile, FileContentError>> WriteAsync(
        FileUpload upload,
        Guid fileId,
        Stream content,
        CancellationToken cancellationToken)
    {
        if (await FindRowAsync(upload, fileId, cancellationToken).ConfigureAwait(false) is not { } file
            || file.UploadExpiresAt <= time.GetUtcNow())
        {
            return (FileContentError)new FileErrors.NotFound(fileId);
        }

        if (file.State != FileState.Pending)
            return (FileContentError)new FileErrors.AlreadyUploaded();

        var path = FilePath.Parse(file.Path, null);
        var hashing = new HashingStream(content, file.Size);
        await using (hashing.ConfigureAwait(false))
        {
            try
            {
                // Never replaced: what is judged later are the bytes that were accepted.
                if (!await storage.TryCreateAsync(FileUploadOptions.ZoneContainer, path, hashing, cancellationToken)
                    .ConfigureAwait(false))
                {
                    return (FileContentError)new FileErrors.AlreadyUploaded();
                }
            }
            catch (Exception) when (hashing.IsTooLong)
            {
                return (FileContentError)new FileErrors.SizeMismatch(file.Size);
            }

            return await AcceptAsync(upload, file, path, hashing, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<Result<StoredFile, FileContentError>> CompleteAsync(
        FileUpload upload,
        Guid fileId,
        CancellationToken cancellationToken)
    {
        if (await FindRowAsync(upload, fileId, cancellationToken).ConfigureAwait(false) is not { } file)
            return (FileContentError)new FileErrors.NotFound(fileId);

        if (file.State != FileState.Pending)
            return file.ToStoredFile();

        var path = FilePath.Parse(file.Path, null);
        if (await storage.OpenReadAsync(FileUploadOptions.ZoneContainer, path, cancellationToken)
            .ConfigureAwait(false) is not { } content)
        {
            return (FileContentError)new FileErrors.NotUploaded();
        }

        await using var stream = content.Stream.ConfigureAwait(false);
        var hashing = new HashingStream(content.Stream, file.Size);
        await using (hashing.ConfigureAwait(false))
        {
            if (content.Length == file.Size)
                await hashing.CopyToAsync(Stream.Null, cancellationToken).ConfigureAwait(false);

            return await AcceptAsync(upload, file, path, hashing, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<StoredFile?> FindAsync(FileUpload upload, Guid fileId, CancellationToken cancellationToken) =>
        (await FindRowAsync(upload, fileId, cancellationToken).ConfigureAwait(false))?.ToStoredFile();

    public async Task<DeliveredFile?> PreviewAsync(FileUpload upload, Guid fileId, CancellationToken cancellationToken)
    {
        if (await FindRowAsync(upload, fileId, cancellationToken).ConfigureAwait(false) is not { } row
            || row.ToStoredFile() is not { HasPreview: true } file)
        {
            return null;
        }

        var path = FilePath.Parse(row.Path, null);
        var content = await storage.OpenReadAsync(FileUploadOptions.ZoneContainer, path, cancellationToken)
            .ConfigureAwait(false);
        return content is null ? null : new DeliveredFile(file, content);
    }

    private async Task<Result<StoredFile, FileContentError>> AcceptAsync(
        FileUpload upload,
        FileRow file,
        FilePath path,
        HashingStream read,
        CancellationToken cancellationToken)
    {
        if (read.Count != file.Size)
        {
            return await RefuseAsync(file, path, new FileErrors.SizeMismatch(file.Size), cancellationToken)
                .ConfigureAwait(false);
        }

        var extension = FileType.ExtensionOf(file.Name);
        var type = upload.Types.FirstOrDefault(type => type.Extensions.Contains(extension));
        if (type?.Fits(read.Start) is not true)
        {
            return await RefuseAsync(file, path, new FileErrors.ContentMismatch(extension), cancellationToken)
                .ConfigureAwait(false);
        }

        if (upload.Variants.Count > 0 && await HasTooManyPixelsAsync(path, cancellationToken).ConfigureAwait(false))
        {
            var tooLarge = new FileErrors.ImageTooLarge(ImageResizer.MaxPixels);
            return await RefuseAsync(file, path, tooLarge, cancellationToken).ConfigureAwait(false);
        }

        var now = time.GetUtcNow();
        file.Hash = read.Hash();
        file.State = FileState.Scanning;
        (file.ReceivedAt, file.NextScanAt, file.ScanDeadline) = (now, now, now + upload.ScanDeadline);
        records.Audit.Record(FileAudit.Uploaded, file);
        try
        {
            await records.Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request accepted or refused the content first.
            return (FileContentError)new FileErrors.AlreadyUploaded();
        }

        scans.Notify();
        return file.ToStoredFile();
    }

    // Refused before the scan: the user hears it now.
    private async Task<bool> HasTooManyPixelsAsync(FilePath path, CancellationToken cancellationToken)
    {
        if (await storage.OpenReadAsync(FileUploadOptions.ZoneContainer, path, cancellationToken)
            .ConfigureAwait(false) is not { } content)
        {
            return false;
        }

        await using var stream = content.Stream.ConfigureAwait(false);
        return ImageResizer.HasTooManyPixels(content.Stream);
    }

    // The record first, guarded by its version: content that was accepted is never deleted, so never replaced either.
    private async Task<Result<StoredFile, FileContentError>> RefuseAsync(
        FileRow file,
        FilePath path,
        FileContentError error,
        CancellationToken cancellationToken)
    {
        records.Db.Remove(file);
        try
        {
            await records.Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return (FileContentError)new FileErrors.AlreadyUploaded();
        }

        await storage.DeleteAsync(FileUploadOptions.ZoneContainer, path, cancellationToken).ConfigureAwait(false);
        return error;
    }

    // Until the action is saved only the uploader has rights, and only to follow the upload.
    private Task<FileRow?> FindRowAsync(FileUpload upload, Guid fileId, CancellationToken cancellationToken)
    {
        use.EnsureUpload(upload);
        var userId = UserId;
        return records.Rows.FirstOrDefaultAsync(
            file => file.Id == fileId
                && file.Module == use.Module
                && file.Purpose == upload.Purpose
                && file.UploadedBy == userId
                && file.PickedUpAt == null,
            cancellationToken);
    }

    private FileUploadStartError? FindProblem(FileUpload upload, string fileName, long size)
    {
        if (string.IsNullOrWhiteSpace(fileName)
            || fileName.Length > FilesModelBuilderExtensions.NameMaxLength
            || fileName.Any(c => char.IsControl(c) || c is '/' or '\\'))
        {
            return new FileErrors.InvalidName(FilesModelBuilderExtensions.NameMaxLength);
        }

        if (TypeOf(upload, fileName) is null)
        {
            var allowed = upload.Types.SelectMany(type => type.Extensions).Where(_options.AllowedExtensions.Contains);
            return new FileErrors.TypeNotAllowed(FileType.ExtensionOf(fileName), string.Join(", ", allowed));
        }

        if (size <= 0)
            return new FileErrors.Empty();

        var maximum = Math.Min(upload.MaxSize, _options.MaxSize!.Value);
        if (size > maximum)
            return new FileErrors.TooLarge(size, maximum);

        return null;
    }

    private FileType? TypeOf(FileUpload upload, string fileName)
    {
        var extension = FileType.ExtensionOf(fileName);
        return _options.AllowedExtensions.Contains(extension)
            ? upload.Types.FirstOrDefault(type => type.Extensions.Contains(extension))
            : null;
    }
}
