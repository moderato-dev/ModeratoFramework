using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Files;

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
        var notPickedUp = await DeleteNotPickedUpAsync(cancellationToken).ConfigureAwait(false);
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

            content += await DeleteWithoutRecordAsync(folder.Container, old, isZone: false, cancellationToken)
                .ConfigureAwait(false);
            rows += await DeleteWithoutContentAsync(folder, stored, startedAt, cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var name in folders.Where(folder => folder.IsInUse).Select(folder => folder.Name).Distinct())
            content += await CleanZoneAsync(name, cancellationToken).ConfigureAwait(false);

        return new FileCleanupResult(notPickedUp, content, rows);
    }

    private async Task<int> DeleteNotPickedUpAsync(CancellationToken cancellationToken)
    {
        var startedBefore = time.GetUtcNow() - _options.PickUpWindow;
        var deleted = 0;
        while (true)
        {
            var files = await records.Rows
                .Where(file => file.PickedUpAt == null && file.StartedAt <= startedBefore)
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
                await storage.DeleteAsync(
                    FileUploadOptions.ZoneContainer,
                    FilePath.Parse(file.Path, null),
                    cancellationToken).ConfigureAwait(false);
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

    private async Task<int> CleanZoneAsync(string folder, CancellationToken cancellationToken)
    {
        var writtenBefore = time.GetUtcNow() - _options.PickUpWindow;
        var old = new List<FilePath>();
        await foreach (var file in storage.ListAsync(FileUploadOptions.ZoneContainer, folder, cancellationToken)
            .ConfigureAwait(false))
        {
            if (file.LastModified <= writtenBefore)
                old.Add(file.Path);
        }

        return await DeleteWithoutRecordAsync(FileUploadOptions.ZoneContainer, old, isZone: true, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<int> DeleteWithoutRecordAsync(
        string container,
        List<FilePath> paths,
        bool isZone,
        CancellationToken cancellationToken)
    {
        var deleted = 0;
        foreach (var batch in paths.Chunk(BatchSize))
        {
            var ids = batch.Select(path => path.FileId).ToList();
            var known = await records.Rows
                .Where(file => ids.Contains(file.Id) && (!isZone || file.PickedUpAt == null))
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
