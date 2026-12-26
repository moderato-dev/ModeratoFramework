using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Files;
using Moderato.Files.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.EntityFrameworkCore.Files;

// Runs in the module that keeps the records, for every module that uses it.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class PickUpFile<TDbContext>(
    IServiceProvider services,
    FilesHostOf<TDbContext> host,
    IFileStorage storage,
    TimeProvider time,
    ILogger<PickUpFile<TDbContext>> logger
) : IIntegrationEventHandler<FilePickedUp>
    where TDbContext : DbContext
{
    public async Task<MessageOutcome> HandleAsync(
        FilePickedUp integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        var records = services.GetRequiredKeyedService<FileRecords>(host.Module);
        var owner = new FileOwner(integrationEvent.OwnerType, integrationEvent.OwnerId);
        var file = await records.FindAsync(context.Source, integrationEvent.FileId, cancellationToken)
            .ConfigureAwait(false);
        var upload = file is null ? null : FileVariants.UploadOf(services.GetServices<FilesUse>(), file);
        if (file?.PickedUpAt is not null && file.IsOwnedBy(owner))
        {
            // A retry: the file is in, the variants may not be.
            await EnsureVariantsAsync(file, upload, cancellationToken).ConfigureAwait(false);
            return MessageOutcome.Handled;
        }

        if (file is null || file.PickedUpAt is not null)
            return MessageOutcome.Reject(new FileErrors.Unknown(integrationEvent.FileId));

        if (file.State != FileState.Clean)
            return MessageOutcome.Reject(new FileErrors.NotClean(file.State));

        var path = FilePath.Parse(file.Path, null);
        if (!await CopyAsync(file, path, cancellationToken).ConfigureAwait(false))
            return MessageOutcome.Reject(new FileErrors.NotUploaded());

        (file.OwnerType, file.OwnerId, file.PickedUpAt) = (owner.EntityType, owner.EntityId, time.GetUtcNow());
        records.Audit.Record(FileAudit.PickedUp, file);
        await records.Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // After the save: when this fails the cleanup removes what is left in the zone.
        await storage.DeleteAsync(FileUploadOptions.ZoneContainer, path, cancellationToken).ConfigureAwait(false);
        await EnsureVariantsAsync(file, upload, cancellationToken).ConfigureAwait(false);
        return MessageOutcome.Handled;
    }

    // The file is clean here: the pick-up only goes on after the scan. Until the variants exist the app shows a
    // placeholder.
    private Task EnsureVariantsAsync(FileRow file, FileUpload? upload, CancellationToken cancellationToken) =>
        upload is { Variants.Count: > 0 }
            ? FileVariants.EnsureAsync(storage, file, upload, logger, cancellationToken)
            : Task.CompletedTask;

    // Only the bytes that were accepted and scanned leave the zone, whatever happened to it since.
    private async Task<bool> CopyAsync(FileRow file, FilePath path, CancellationToken cancellationToken)
    {
        if (await storage.OpenReadAsync(FileUploadOptions.ZoneContainer, path, cancellationToken)
            .ConfigureAwait(false) is not { } content)
        {
            return false;
        }

        await using var stream = content.Stream.ConfigureAwait(false);
        var hashing = new HashingStream(content.Stream, long.MaxValue);
        await using (hashing.ConfigureAwait(false))
        {
            await storage.WriteAsync(file.Container, path, hashing, cancellationToken).ConfigureAwait(false);
            if (hashing.Hash() == file.Hash)
                return true;
        }

        await storage.DeleteAsync(file.Container, path, cancellationToken).ConfigureAwait(false);
        return false;
    }
}

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class DeleteRemovedFiles<TDbContext>(
    IServiceProvider services,
    FilesHostOf<TDbContext> host,
    IFileStorage storage
) : IIntegrationEventHandler<FilesRemoved>
    where TDbContext : DbContext
{
    public async Task<MessageOutcome> HandleAsync(
        FilesRemoved integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        var records = services.GetRequiredKeyedService<FileRecords>(host.Module);
        var files = await records.Rows
            .Where(file => file.Module == context.Source
                && file.OwnerType == integrationEvent.OwnerType
                && file.OwnerId == integrationEvent.OwnerId
                && (integrationEvent.FileId == null || file.Id == integrationEvent.FileId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var file in files)
        {
            // Before the record: a redelivery finds what is left.
            await storage.DeleteAsync(file.Container, FilePath.Parse(file.Path, null), cancellationToken)
                .ConfigureAwait(false);
            await FileVariants.DeleteAsync(
                storage,
                file,
                FileVariants.UploadOf(services.GetServices<FilesUse>(), file),
                cancellationToken).ConfigureAwait(false);
            records.Audit.Record(FileAudit.Deleted, file);
            records.Db.Remove(file);
        }

        await records.Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return MessageOutcome.Handled;
    }
}

// The handlers are registered by type only; this tells them the module of their DbContext.
internal sealed record FilesHostOf<TDbContext>(string Module)
    where TDbContext : DbContext;
