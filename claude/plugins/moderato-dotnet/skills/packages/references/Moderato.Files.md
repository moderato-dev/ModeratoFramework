# Moderato.Files

File storage: bytes in and out by key, in containers the host configures, with the files of one tenant never in reach of another (ADR-0059).

## Install
1. `<PackageReference Include="Moderato.Files.AzureBlob" />` in the host: one adapter, it brings this package.
2. Host: `builder.AddModeratoFiles(files => files.UseAzureBlob())`; with uploads also a scanner (below).
3. Configure the containers (below). The app does not start without a choice for `ContainerCreation` and every `Delivery`.

|Adapter|Choose for|Links (download, upload)|
|-|-|-|
|[Moderato.Files.AzureBlob](Moderato.Files.AzureBlob.md)|Azure|Yes|
|[Moderato.Files.S3](Moderato.Files.S3.md)|AWS, or a storage that speaks the S3 API|Yes|
|[Moderato.Files.FileSystem](Moderato.Files.FileSystem.md)|Local development, one server or a shared directory|No: `Stream` only|

## Use
`IFileStorage` (scoped) works for the tenant of the scope. It is for file packages and adapters of a module, not for handlers; it checks no permissions, the owning module does. A module uses [Files](../../dotnet-backend/references/files.md).

```csharp
var path = storage.CreatePath("floorplans", fileId);           // <tenant>/floorplans/<file id>; keep path.ToString() in the file record
await storage.WriteAsync("documents", path, body, cancellationToken);

var download = await storage.DownloadAsync("documents", path, new("plan.pdf", "application/pdf"), cancellationToken);
return download switch
{
    FileContent content => Results.Stream(content.Stream, "application/pdf", "plan.pdf"),
    FileRedirect redirect => Results.Redirect(redirect.Location.AbsoluteUri),
    FileMissing => Results.NotFound(),
};
```

|Call|Behaviour|
|-|-|
|`WriteAsync`|Replaces an existing file; visible only when all bytes are in. The stream needs no length|
|`TryCreateAsync`|Writes a new file, never replaces one: `false` when it is already there|
|`OpenReadAsync`|Always the content, for the server itself (scan, preview); `null` = no such file|
|`DownloadAsync`|Union: content or redirect, by the container's `Delivery`, or `FileMissing` (a redirect does not check)|
|`CreateUploadLinkAsync`|A signed link for one new file, never replaces one; `null` = this storage has no links|
|`ListAsync`|The files in a folder of the tenant, with the time they were written|
|`ListFoldersAsync`|The same for every folder whose name starts with a prefix (the variant folders `<folder>--<name>`)|
|`ScanAsync`|Asks the scanner once; for file packages|
|`DeleteAsync`|No error when already gone|
|Path of another tenant, or a tenant's path in host scope|`InvalidOperationException`|
|Missing container|Throws; never "no such file"|

## Configure
```json
"Moderato": { "Files": {
  "ContainerCreation": "Check",
  "Containers": {
    "uploads": { "Delivery": "Stream" },
    "documents": { "Delivery": "Redirect", "StorageName": "shop-documents" },
    "contracts": { "Delivery": "Stream", "Account": "legal" }
  }
} }
```

|Setting (`Moderato:Files:…`)|Default|Meaning|
|-|-|-|
|`ContainerCreation`|none, required|`Check`: the infrastructure creates the containers, the app does not start when one is missing · `Create`: the app creates them at start, needs the right to|
|`Containers:<name>:Delivery`|none, required|`Stream`: through the app, needed for storage in a private network · `Redirect`: to a storage link that works for whoever holds it until it expires|
|`Containers:<name>:StorageName`|`<name>`|Real container, bucket or directory: 3 to 63 lowercase letters, digits, single hyphens|
|`Containers:<name>:Account`|default account|A named account of the adapter (`Accounts:<name>`)|
|`DownloadLinkLifetime`|`00:01:00`|1 second to 1 hour|

Uploads through `Moderato.Files.EntityFrameworkCore` need the containers `uploads` (the upload zone) and `quarantine` (infected files).

## Scanner
An app with uploads does not start without one of these in `AddModeratoFiles`:

|Choice|For|
|-|-|
|`UseDefenderForStorage()`|Azure ([Moderato.Files.AzureBlob](Moderato.Files.AzureBlob.md))|
|`UseDevScanner(duration)`|Only Development and Testing, elsewhere the app does not start. Finds the EICAR test text; `duration` shows the scanning state for a while|
|`UseNoScanner()`|No scan, every file counts as clean: on purpose, visible in code|
|`UseScanner(provider => …)`|Your own `IFileScanner`|

`IFileScanner.ScanAsync(file)` answers `ScanClean`, `ScanThreat`, `ScanWaiting` or `ScanFailure`. Read the bytes with `file.OpenReadAsync` (ClamAV), or look up the verdict of the storage by `file.Blob` and answer `ScanWaiting` until it is there (Defender, GuardDuty). No verdict is never clean.

## Tenants
|Database|Files|How|
|-|-|-|
|Shared|A folder per tenant in the shared containers|Default|
|Own|Own containers `<storage name>-<tenant ID>`, optionally in an own account; storage name at most 30 characters|`files.UseTenantIsolation<T>()`|

- `T : ITenantFileIsolation` answers per tenant `new SharedContainers()` or `new OwnContainers(account)`; follow the isolation of the tenant's database.
- The path starts with the tenant in both cases, so a tenant can move without changing file records.
- Start checks or creates the containers of every tenant in `ITenantCatalog`. The step that creates or moves a tenant calls `IFileContainers.CreateForTenantAsync`.
- An app without multitenancy has paths without tenant.

## Own adapter
Implement `IBlobStore` (singleton) and register it with `files.UseAdapter("Name", services => …)`; `NamedAccounts<TOptions>` binds the accounts. Contract tests: `tests/Shared/FilesContract/` in the framework repository.

## Rules
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md) · [Multitenancy](../../dotnet-backend/references/multitenancy.md)
