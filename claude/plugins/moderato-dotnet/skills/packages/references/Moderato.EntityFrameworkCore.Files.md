# Moderato.EntityFrameworkCore.Files

The file records of a module on EF Core and SQL Server: upload zone, pick-up through the outbox, audited downloads, deletion with the owner and cleanup (ADR-0059). How to build with it: [Files](../../dotnet-backend/references/files.md).

## Install
1. `<PackageReference Include="Moderato.EntityFrameworkCore.Files" />` in `<M>.Infrastructure.Database` (not in a layer package).
2. Messaging of the module: `UseEntityFrameworkFiles<TDbContext>(files => …)`, next to `UseEntityFrameworkOutbox` and `UseEntityFrameworkAuditing`.
3. Host: a storage adapter ([Moderato.Files](Moderato.Files.md)) with the container `uploads` and the containers of the definitions, and the limits below.
4. Where the records are kept, choose one:

|Records|Do|
|-|-|
|In the module|`HostEntityFrameworkFiles<TDbContext>()`; `modelBuilder.ApplyModeratoFiles()` after `HasDefaultSchema`; migration `Execute.Sql(FileTableScripts.CreateV1("events"))`; a daily job that calls `IFileCleanup`|
|Central|`files.StoredIn("files")` and [Moderato.Modules.Files](Moderato.Modules.Files.md)|

## Use
```csharp
// The daily job of a module that keeps its own records: AddRecurring(…, RecurringScope.Host)
public sealed class CleanUpFilesJob(
    [FromKeyedServices("events")] IFileCleanup cleanup
) : IJob<CleanUpFilesArgs>
{
    public static string Name => "events.clean-up-files";

    public async Task<JobOutcome> ExecuteAsync(
        CleanUpFilesArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        await cleanup.CleanUpAsync(cancellationToken);
        return JobOutcome.Succeeded;
    }
}
```

|Type|Meaning|
|-|-|
|`files.Upload(definition)`|Every definition, also in a host without endpoints|
|`files.Owner<TRow>(entityType, id, onDelete)`|Files go with the deleted row; `OwnerDeletion.KeepFiles` keeps them|
|`files.StoredIn(module)`|Keeps the records in another module|
|`HostEntityFrameworkFiles<TDbContext>(usedBy)`|Keeps records of the listed modules; none = its own|
|`IFileCleanup` (keyed by module)|One cleanup of the host and every tenant|

## Behaviour
|Step|What happens|
|-|-|
|Content received|SHA-256 and size in the record; another size than announced is refused|
|Pick-up|The handler checks uploader, purpose and state; after the commit the message copies the content from zone to final container and compares the SHA-256: content changed after the check never leaves the zone|
|Same file, same owner again|No error, nothing changes|
|Remove, owner deleted|Record and content go after the commit, through the outbox|
|Cleanup against a pick-up|Row version: the pick-up wins|
|Audit|`audit.files.uploaded` · `picked-up` · `deleted` · `downloaded` (category `read`)|

## Cleanup
|Left over|Deleted|
|-|-|
|File no action picked up|After `PickUpWindow`|
|Content in the zone without a record|After `PickUpWindow`|
|Content elsewhere without a record|After `OrphanRetention`|
|Record without content|When the content stays away for `OrphanRetention`|

Only in folders of registered definitions. Do not put other files in them.

## Configure
|Setting (`Moderato:Files:Uploads:…`)|Default|Meaning|
|-|-|-|
|`MaxSize`|none, required|Largest file in bytes; the ceiling of every definition|
|`AllowedExtensions`|none, required|`["pdf", "png"]`; narrows every definition: an upload of another type answers `files.type-not-allowed`|
|`UploadLifetime`|`01:00:00`|How long content is accepted; 1 minute to 1 day|
|`PickUpWindow`|`1.00:00:00`|1 hour to 30 days, longer than `UploadLifetime`|
|`OrphanRetention`|`7.00:00:00`|1 day to 1 year; long enough to restore a backup|

## Rules
- Until a scanner is configured no file becomes `Clean`: uploads work, a pick-up answers 409 `files.not-clean`.
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md) · [Moderato.Migrations](Moderato.Migrations.md)
