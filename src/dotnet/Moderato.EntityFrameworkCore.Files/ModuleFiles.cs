using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.Files;
using Moderato.Files.Abstractions;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Moderato.EntityFrameworkCore.Files;

internal sealed partial class ModuleFiles<TDbContext>(
    FilesUse use,
    FileRecords records,
    IOutbox outbox,
    IFileStorage storage,
    ICurrentUser user,
    IAuditRecorder audit,
    IAuditPolicy policy,
    ILogger logger
) : IFiles
    where TDbContext : DbContext
{
    public async Task<Result<StoredFile, FilePickUpError>> PickUpAsync(
        FileUpload upload,
        Guid fileId,
        FileOwner owner,
        CancellationToken cancellationToken)
    {
        use.EnsureUpload(upload);
        use.EnsureOwnerType(owner.EntityType);
        var file = await records.Rows.AsNoTracking()
            .FirstOrDefaultAsync(
                file => file.Id == fileId && file.Module == use.Module && file.Purpose == upload.Purpose,
                cancellationToken).ConfigureAwait(false);
        if (file?.PickedUpAt is not null && file.IsOwnedBy(owner))
            return file.ToStoredFile();

        if (file is null || file.PickedUpAt is not null || user.UserId is null || file.UploadedBy != user.UserId)
            return (FilePickUpError)new FileErrors.Unknown(fileId);

        if (file.State != FileState.Clean)
            return (FilePickUpError)new FileErrors.NotClean(file.State);

        outbox.Publish(
            new ModuleFilePickedUp<TDbContext>(fileId, owner.EntityType, owner.EntityId),
            PartitionKeyOf(owner));
        return file.ToStoredFile();
    }

    public void Remove(FileOwner owner, Guid fileId) => Publish(outbox, owner, fileId);

    public void RemoveAll(FileOwner owner) => Publish(outbox, owner, fileId: null);

    public async Task<StoredFile?> FindAsync(FileOwner owner, Guid fileId, CancellationToken cancellationToken) =>
        (await FindRowAsync(owner, fileId, cancellationToken).ConfigureAwait(false))?.ToStoredFile();

    public async Task<DeliveredFile?> DownloadAsync(
        FileOwner owner,
        Guid fileId,
        CancellationToken cancellationToken)
    {
        if (await FindRowAsync(owner, fileId, cancellationToken).ConfigureAwait(false) is not
            { State: FileState.Clean } file)
        {
            return null;
        }

        var download = await storage.DownloadAsync(
            file.Container,
            FilePath.Parse(file.Path, null),
            new FileDownloadHeaders(file.Name, file.ContentType),
            cancellationToken).ConfigureAwait(false);
        if (download is FileMissing)
        {
            LogContentMissing(logger, file.Id);
            return null;
        }

        try
        {
            await RecordDownloadAsync(file, owner, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await CloseAsync(download).ConfigureAwait(false);
            throw;
        }

        return new DeliveredFile(file.ToStoredFile(), download);
    }

    public async Task<DeliveredFile?> DownloadVariantAsync(
        FileOwner owner,
        Guid fileId,
        string variant,
        CancellationToken cancellationToken)
    {
        if (await FindRowAsync(owner, fileId, cancellationToken).ConfigureAwait(false) is not
            { State: FileState.Clean } file
            || FileVariants.UploadOf([use], file)?.Variants.FirstOrDefault(other => other.Name == variant)
                is not { } size)
        {
            return null;
        }

        var name = $"{Path.GetFileNameWithoutExtension(file.Name)}-{size.Name}.webp";
        var path = FileVariants.PathOf(storage, file, size);
        var download = await storage.DownloadAsync(
            file.Container,
            path,
            new FileDownloadHeaders(name, FileVariant.ContentType),
            cancellationToken).ConfigureAwait(false);
        // Not made yet, or never (not an image): no error, the caller shows a placeholder.
        var stored = file.ToStoredFile() with { Name = name, ContentType = FileVariant.ContentType };
        if (download is FileMissing)
            return null;

        // A signed link says nothing about the blob: look first, or a missing variant is a storage 404.
        var isMissing = download is FileRedirect
            && !await ExistsAsync(file.Container, path, cancellationToken).ConfigureAwait(false);
        if (isMissing)
            return null;

        return new DeliveredFile(stored, download);
    }

    private async Task<bool> ExistsAsync(string container, FilePath path, CancellationToken cancellationToken)
    {
        if (await storage.OpenReadAsync(container, path, cancellationToken).ConfigureAwait(false) is not { } content)
            return false;

        await content.Stream.DisposeAsync().ConfigureAwait(false);
        return true;
    }

    // One partition per owner: a removal never overtakes the pick-up before it.
    internal static void Publish(IOutbox outbox, FileOwner owner, Guid? fileId) =>
        outbox.Publish(
            new ModuleFilesRemoved<TDbContext>(owner.EntityType, owner.EntityId, fileId),
            PartitionKeyOf(owner));

    private static ValueTask CloseAsync(FileDownload download) => download switch
    {
        FileContent content => content.Stream.DisposeAsync(),
        FileRedirect or FileMissing => ValueTask.CompletedTask,
    };

    private static string PartitionKeyOf(FileOwner owner)
    {
        var key = $"{owner.EntityType}:{owner.EntityId}";
        return key.Length <= 200 ? key : key[..200];
    }

    private Task<FileRow?> FindRowAsync(FileOwner owner, Guid fileId, CancellationToken cancellationToken) =>
        records.Rows.AsNoTracking().FirstOrDefaultAsync(
            file => file.Id == fileId
                && file.Module == use.Module
                && file.OwnerType == owner.EntityType
                && file.OwnerId == owner.EntityId
                && file.PickedUpAt != null,
            cancellationToken);

    private async Task RecordDownloadAsync(FileRow file, FileOwner owner, CancellationToken cancellationToken)
    {
        try
        {
            await audit.RecordAndSaveAsync(
                FileAudit.Downloaded,
                FileAudit.ParametersOf(file),
                AuditCategory.Read,
                new AuditSubject(owner.EntityType, owner.EntityId),
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException
            && policy.GetLevel(use.Module, owner.EntityType) != AuditLevel.Reads)
        {
            LogDownloadNotRecorded(logger, exception, file.Id);
        }
    }

    [LoggerMessage(LogLevel.Error, "File {FileId} has a record but no content in the storage.")]
    private static partial void LogContentMissing(ILogger logger, Guid fileId);

    [LoggerMessage(LogLevel.Error, "The download of file {FileId} is not in the audit trail.")]
    private static partial void LogDownloadNotRecorded(ILogger logger, Exception exception, Guid fileId);
}
