using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Files;
using Moderato.Files.Abstractions;

namespace Moderato.EntityFrameworkCore.Files;

// The files of the tenant of the scope.
internal sealed partial class TenantFileCleanup(
    FileRecords records,
    IEnumerable<FilesUse> uses,
    IFileStorage storage,
    IOptions<FileUploadOptions> options,
    TimeProvider time,
    ILogger logger
)
{
    private const int BatchSize = 500;

    private readonly FileUploadOptions _options = options.Value;

    public async Task<FileCleanupResult> CleanUpAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var startedBefore = now - _options.PickUpWindow;
        var notPickedUp = await DeleteAsync(
            file => file.PickedUpAt == null && file.State != FileState.Infected && file.StartedAt <= startedBefore,
            cancellationToken).ConfigureAwait(false);
        var scannedBefore = now - _options.EvidenceRetention;
        var evidence = await DeleteAsync(
            file => file.State == FileState.Infected && file.ScannedAt <= scannedBefore,
            cancellationToken).ConfigureAwait(false);
        var folders = await FoldersAsync(cancellationToken).ConfigureAwait(false);
        var (content, rows) = (0, 0);
        foreach (var folder in folders)
        {
            var startedAt = time.GetUtcNow();
            var stored = new HashSet<Guid>();
            var old = new List<FilePath>();
            await foreach (var file in storage.ListAsync(folder.Container, folder.Name, cancellationToken)
                .ConfigureAwait(false))
            {
                stored.Add(file.Path.FileId);
                if (folder.IsInUse && file.LastModified <= startedAt - _options.OrphanRetention)
                    old.Add(file.Path);
            }

            content += await DeleteWithoutRecordAsync(folder.Container, old, _ => true, cancellationToken)
                .ConfigureAwait(false);
            rows += await DeleteWithoutContentAsync(folder, stored, startedAt, cancellationToken)
                .ConfigureAwait(false);
            // Only a folder in use: an old record's folder may now belong to another module, whose variants lie there.
            if (folder.IsInUse)
                content += await CleanVariantFoldersAsync(folder, cancellationToken).ConfigureAwait(false);
        }

        foreach (var name in folders.Where(folder => folder.IsInUse).Select(folder => folder.Name).Distinct())
        {
            content += await CleanFolderAsync(
                FileUploadOptions.ZoneContainer,
                name,
                _options.PickUpWindow,
                file => file.PickedUpAt == null && file.QuarantinedAt == null,
                cancellationToken).ConfigureAwait(false);
            content += await CleanFolderAsync(
                FileUploadOptions.QuarantineContainer,
                name,
                _options.OrphanRetention,
                file => file.State == FileState.Infected,
                cancellationToken).ConfigureAwait(false);
        }

        return new FileCleanupResult(notPickedUp, content, rows, evidence);
    }

    // Files that never reached their final container: the content lies in the upload zone or the quarantine.
    private async Task<int> DeleteAsync(
        Expression<Func<FileRow, bool>> isOver,
        CancellationToken cancellationToken)
    {
        var deleted = 0;
        while (true)
        {
            var files = await records.Rows
                .Where(isOver)
                .OrderBy(file => file.StartedAt)
                .Take(BatchSize)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            var deletedNow = 0;
            foreach (var file in files)
            {
                // The record first, guarded by its version: a pick-up at the same moment wins and keeps its content.
                if (!await DeleteAsync(file, cancellationToken).ConfigureAwait(false))
                    continue;

                deletedNow++;
                var path = FilePath.Parse(file.Path, null);
                await storage.DeleteAsync(FileUploadOptions.ZoneContainer, path, cancellationToken)
                    .ConfigureAwait(false);
                if (file.State is FileState.Infected)
                {
                    await storage.DeleteAsync(FileUploadOptions.QuarantineContainer, path, cancellationToken)
                        .ConfigureAwait(false);
                }
            }

            deleted += deletedNow;
            if (files.Count < BatchSize || deletedNow == 0)
                return deleted;
        }
    }

    // The folders of today's uploads, and older ones that records still point to.
    private async Task<IReadOnlyList<CleanedFolder>> FoldersAsync(CancellationToken cancellationToken)
    {
        var inUse = uses.Where(use => use.StoredIn == records.Module)
            .SelectMany(use => use.Uploads)
            .Select(upload => new CleanedFolder(upload.Container, upload.Folder, IsInUse: true))
            .Distinct()
            .ToList();
        var recorded = await records.Rows
            .Where(file => file.PickedUpAt != null)
            .Select(file => new { file.Container, file.Folder })
            .Distinct()
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return
        [
            .. inUse,
            .. recorded.Select(folder => new CleanedFolder(folder.Container, folder.Folder, IsInUse: false))
                .Where(folder => !inUse.Contains(folder with { IsInUse = true })),
        ];
    }

    // Variants ('<folder>--<name>') of a file without record: whatever their name was, also a renamed or removed one.
    private async Task<int> CleanVariantFoldersAsync(CleanedFolder folder, CancellationToken cancellationToken)
    {
        var writtenBefore = time.GetUtcNow() - _options.OrphanRetention;
        var old = new List<FilePath>();
        await foreach (var file in storage.ListFoldersAsync(folder.Container, $"{folder.Name}--", cancellationToken)
            .ConfigureAwait(false))
        {
            if (file.LastModified <= writtenBefore)
                old.Add(file.Path);
        }

        return await DeleteWithoutRecordAsync(folder.Container, old, _ => true, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<int> CleanFolderAsync(
        string container,
        string folder,
        TimeSpan retention,
        Expression<Func<FileRow, bool>> isKept,
        CancellationToken cancellationToken)
    {
        var writtenBefore = time.GetUtcNow() - retention;
        var old = new List<FilePath>();
        await foreach (var file in storage.ListAsync(container, folder, cancellationToken)
            .ConfigureAwait(false))
        {
            if (file.LastModified <= writtenBefore)
                old.Add(file.Path);
        }

        return await DeleteWithoutRecordAsync(container, old, isKept, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<int> DeleteWithoutRecordAsync(
        string container,
        List<FilePath> paths,
        Expression<Func<FileRow, bool>> isKept,
        CancellationToken cancellationToken)
    {
        var deleted = 0;
        foreach (var batch in paths.Chunk(BatchSize))
        {
            var ids = batch.Select(path => path.FileId).ToList();
            var known = await records.Rows
                .Where(file => ids.Contains(file.Id))
                .Where(isKept)
                .Select(file => file.Id)
                .ToHashSetAsync(cancellationToken).ConfigureAwait(false);
            foreach (var path in batch.Where(path => !known.Contains(path.FileId)))
            {
                await storage.DeleteAsync(container, path, cancellationToken).ConfigureAwait(false);
                LogContentWithoutRecord(logger, path.FileId, container);
                deleted++;
            }
        }

        return deleted;
    }

    private async Task<int> DeleteWithoutContentAsync(
        CleanedFolder folder,
        HashSet<Guid> stored,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        var deleted = 0;
        var after = Guid.Empty;
        while (true)
        {
            var batch = await records.Rows
                .Where(file => file.Container == folder.Container
                    && file.Folder == folder.Name
                    && file.PickedUpAt != null
                    && file.PickedUpAt < startedAt
                    && file.Id > after)
                .OrderBy(file => file.Id)
                .Select(file => new { file.Id, file.MissingSince })
                .Take(BatchSize)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            foreach (var row in batch.Where(row => row.MissingSince is not null || !stored.Contains(row.Id)))
            {
                if (await UpdateMissingAsync(row.Id, stored.Contains(row.Id), cancellationToken).ConfigureAwait(false))
                    deleted++;
            }

            if (batch.Count < BatchSize)
                return deleted;

            after = batch[^1].Id;
        }
    }

    // Content can come back from a backup: the record only goes when it stays away.
    private async Task<bool> UpdateMissingAsync(Guid fileId, bool isStored, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (await records.Rows.FirstOrDefaultAsync(file => file.Id == fileId, cancellationToken)
            .ConfigureAwait(false) is not { } file)
        {
            return false;
        }

        if (!isStored && file.MissingSince <= now - _options.OrphanRetention)
            return await DeleteAsync(file, cancellationToken).ConfigureAwait(false);

        if (!isStored && file.MissingSince is null)
            LogRecordWithoutContent(logger, fileId);
        file.MissingSince = isStored ? null : file.MissingSince ?? now;
        await SaveAsync(file, cancellationToken).ConfigureAwait(false);
        return false;
    }

    private async Task<bool> DeleteAsync(FileRow file, CancellationToken cancellationToken)
    {
        records.Audit.Record(FileAudit.Deleted, file);
        records.Db.Remove(file);
        return await SaveAsync(file, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> SaveAsync(FileRow file, CancellationToken cancellationToken)
    {
        try
        {
            await records.Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // Somebody else changed it; with the row its staged audit record is forgotten too.
            records.Db.ChangeTracker.Clear();
            return false;
        }
        finally
        {
            records.Db.Entry(file).State = EntityState.Detached;
        }
    }

    [LoggerMessage(LogLevel.Warning, "Deleted content {FileId} from container {Container}: it has no record.")]
    private static partial void LogContentWithoutRecord(ILogger logger, Guid fileId, string container);

    [LoggerMessage(LogLevel.Warning, "File {FileId} has no content in the storage; its record is deleted later.")]
    private static partial void LogRecordWithoutContent(ILogger logger, Guid fileId);

    private sealed record CleanedFolder(string Container, string Name, bool IsInUse);
}
