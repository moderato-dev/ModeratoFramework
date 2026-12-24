# Files (ADR-0059)

Upload first, then the action uses the file; every download goes through the owning module's endpoint. Opt-in packages: [Files.Abstractions](../../packages/references/Moderato.Files.Abstractions.md) (Application), [AspNetCore.Files](../../packages/references/Moderato.AspNetCore.Files.md) (Api), [EntityFrameworkCore.Files](../../packages/references/Moderato.EntityFrameworkCore.Files.md) (Infrastructure.Database), [Files](../../packages/references/Moderato.Files.md) + one adapter (host).

## Steps
|Step|Who|What|
|-|-|-|
|1. Start|Browser → module's upload endpoint|Name and size checked; a record with the limits is made|
|2. Send|Browser → app, or straight to the storage|Into the `uploads` container (the upload zone); size and real format checked (renamed file: 400 `files.content-mismatch`), SHA-256 recorded|
|3. Scan|Framework, with the scanner the host chose|`Scanning` → `Clean`, `Infected` or `ScanFailed` (no verdict in 15 minutes); the uploader follows it with `GET {fileId}`. Only `Clean` is usable|
|4. Use|The action's handler|`PickUpAsync`: checked now, moved to its container moments after `SaveChanges`, through the outbox|
|5. Download|Module's own `GET`|Access rule on every click, audited, streamed or redirected|

A file no action uses is deleted after `PickUpWindow` (24 hours).

## 1. Definition, one per upload action (Application)
```csharp
public static class EventFiles
{
    public const string OwnerType = "event";   // the entity type key of the audit policy

    public static readonly FileUpload Floorplan = new("events.floorplan")
    {
        Container = "documents",
        Folder = "floorplans",
        MaxSize = 10.Megabytes,
        Types = [FileType.Pdf, FileType.Png],
    };

    public static FileOwner OwnerOf(EventId id) => FileOwner.Of(OwnerType, id);
}
```
- Large files: `Transfer = FileTransfer.DirectToStorage` (signed link, valid `UploadLifetime`).
- `ScanDeadline`: 1 minute to 12 hours, for files that take longer to scan. A type of your own: `new FileType("video/mp4", "mp4") { Signatures = ["?? ?? ?? ?? 66 74 79 70"] }`.
- The host sets the ceiling (`Moderato:Files:Uploads`); a definition can only be stricter.

## 2. Registration (Infrastructure.Database)
```csharp
messaging
    .UseEntityFrameworkOutbox<EventsDbContext>()
    .UseEntityFrameworkAuditing<EventsDbContext>(audit => audit.Entity<Event>(EventFiles.OwnerType, e => e.Id))
    .UseEntityFrameworkFiles<EventsDbContext>(files => files
        .Upload(EventFiles.Floorplan)
        .Owner<Event>(EventFiles.OwnerType, e => e.Id))
    .HostEntityFrameworkFiles<EventsDbContext>();   // records in this module
```
Records in the central module instead: `files.StoredIn("files")`, no `HostEntityFrameworkFiles`, and the host adds [Moderato.Modules.Files](../../packages/references/Moderato.Modules.Files.md). Handlers and endpoints stay the same.

The host chooses the scanner too, without a default:
```csharp
builder.AddModeratoFiles(files =>
{
    files.UseAzureBlob();
    if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
        files.UseDevScanner();
    else
        files.UseDefenderForStorage();   // or UseNoScanner(): every file counts as clean
});
```

## 3. Use the file in the action
```csharp
public sealed class SetFloorplanHandler(
    IEventRepository events,
    [FromKeyedServices(EventsNames.Module)] IFiles files
)
{
    public async Task<Result<SetFloorplanError>> HandleAsync(
        EventId id,
        SetFloorplanRequest request,
        CancellationToken cancellationToken)
    {
        var @event = await events.GetAsync(id, cancellationToken);
        if (@event is null)
            return (SetFloorplanError)new EventErrors.NotFound(id);

        var owner = EventFiles.OwnerOf(id);
        var pickedUp = await files.PickUpAsync(EventFiles.Floorplan, request.FileId, owner, cancellationToken);
        if (pickedUp.IsFailure)
        {
            return pickedUp.Error switch
            {
                FileErrors.Unknown unknown => (SetFloorplanError)unknown,
                FileErrors.NotClean notClean => (SetFloorplanError)notClean,
            };
        }

        if (@event.FloorplanId is { } replaced && replaced != request.FileId)
            files.Remove(owner, replaced);

        @event.SetFloorplan(request.FileId);
        return await events.SaveAsync(@event, cancellationToken);   // saves the pick-up too
    }
}
```
The aggregate keeps the file ID only; name, size and type come from `files.FindAsync(owner, fileId)`.

## 4. Endpoints (Api)
```csharp
app.MapFileUpload("/{id}/floorplan/upload", EventFiles.Floorplan).RequireAuthorization(EventPermissions.Edit);

app.MapGet("/{id}/floorplan", async (EventId id, DownloadFloorplanHandler handler, CancellationToken cancellationToken) =>
        await handler.HandleAsync(id, cancellationToken).ToFileResult())   // null = 404
    .RequireAuthorization(EventPermissions.Read);
```
The handler loads the event, asks `CanAsync`, then returns `files.DownloadAsync(EventFiles.OwnerOf(id), fileId, cancellationToken)`; no access = `null`, the same as no file.

## Rules
- Access first: `IFiles` checks no permissions. Never hand out a storage link or call `IFileStorage` from a handler.
- Every download is recorded (`audit.files.downloaded`, category `read`). With `AuditLevel.Reads` for the owner a download that cannot be recorded fails.
- Deleting the owner through the DbContext deletes its files; keep them with `OwnerDeletion.KeepFiles`. `ExecuteDelete` needs `files.RemoveAll(owner)`.
- Every upload has its own folder or shares one within its module: the start fails when two modules use one folder.
- Never remove a definition while files wait for their action: the cleanup works in the registered folders.
- Malware: moved to the `quarantine` container, kept 30 days, audited (`audit.files.infected`, category `security`); the uploader sees the state, the administrators get the metric alert ([scan](../../packages/references/Moderato.EntityFrameworkCore.Files.md#scan)).
- Tests: `UseDevScanner()` finds the EICAR test text anywhere in a file; poll `GET {fileId}` until `Clean`.
