# Moderato.Files.EntityFrameworkCore

The file records of a module on EF Core and SQL Server: upload zone, malware scan, pick-up through the outbox, audited downloads, deletion with the owner and cleanup (ADR-0059). How to build with it: [Files](../../dotnet-backend/references/files.md).

## Install
1. `<PackageReference Include="Moderato.Files.EntityFrameworkCore" />` in `<M>.Infrastructure.Database` (not in a layer package).
2. Messaging of the module: `UseEntityFrameworkFiles<TDbContext>(files => …)`, next to `UseEntityFrameworkOutbox` and `UseEntityFrameworkAuditing`.
3. Host: a storage adapter ([Moderato.Files](Moderato.Files.md)) with a scanner, the containers `uploads`, `quarantine` and those of the definitions, and the limits below.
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
|Content received|SHA-256 and size in the record; another size than announced, or a start that does not fit the type (`FileType.Signatures`), is refused and ends the upload: start again. Accepted content is never replaced|
|Pick-up|The handler checks uploader, purpose and state; after the commit the message copies the content from zone to final container and compares the SHA-256: content changed after the check never leaves the zone|
|Same file, same owner again|No error, nothing changes|
|Remove, owner deleted|Record and content go after the commit, through the outbox|
|Variants|After the copy the same message makes the `Variants` of the upload (SkiaSharp, WebP, no metadata) in `<folder>--<name>` of the final container; a retry makes the missing ones; no image or over 50 million pixels: none, the file stays; deleted with the original. `DownloadVariantAsync` gives `null` until they exist|
|Cleanup against a pick-up|Row version: the pick-up wins|
|Audit|`audit.files.uploaded` · `picked-up` · `deleted` · `downloaded` (category `read`) · `infected` · `scan-failed` (category `security`)|

## Scan
Runs in every host with `HostEntityFrameworkFiles`; hosts never scan the same file at once.

|Answer of the scanner|File|
|-|-|
|Clean|`Clean`; scanner, time and signature version in the record|
|Clean, but the zone holds other content than was accepted (SHA-256)|`ScanFailed`|
|Threat|`Infected`: to the container `quarantine`, security audit (threat, hash, purpose, uploader, scanner), error log, metric `moderato.files.infected`|
|Waiting, failure or exception|Asked again after 2 seconds, then less often, at most a minute apart|
|None before the `ScanDeadline` of the definition (15 minutes)|`ScanFailed`: security audit, error log, metric `moderato.files.scan_failed`; the user uploads again|

- One attempt takes at most a third of the deadline.
- Alert the administrators on both metrics (meter `Moderato.Files`, tags `moderato.module`, `moderato.files.purpose`).
- No endpoint reads `quarantine`. Lock it: only the app's identity, in its own storage account if you want (`Containers:quarantine:Account`).

## Cleanup
|Left over|Deleted|
|-|-|
|File no action picked up|After `PickUpWindow`|
|Infected file and its record|`EvidenceRetention` after the scan|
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
|`PickUpWindow`|`1.00:00:00`|1 hour to 30 days, longer than `UploadLifetime` plus every `ScanDeadline`|
|`EvidenceRetention`|`30.00:00:00`|How long infected files stay as evidence; 1 day to 1 year|
|`IsScanningEnabled`|`true`|`false`: another host with the same modules (the worker) scans|
|`OrphanRetention`|`7.00:00:00`|1 day to 1 year; long enough to restore a backup|

## Rules
- The app does not start without a scanner choice ([Moderato.Files](Moderato.Files.md#scanner)).
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md) · [Moderato.Migrations](Moderato.Migrations.md)
