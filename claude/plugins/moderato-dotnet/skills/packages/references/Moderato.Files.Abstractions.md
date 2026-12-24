# Moderato.Files.Abstractions

What a module's handlers and endpoints see of files: the upload definition, `IFiles`, `IFileUploads` and their errors (ADR-0059). How to build with it: [Files](../../dotnet-backend/references/files.md).

## Install
1. `<PackageReference Include="Moderato.Files.Abstractions" />` in `<M>.Application` (not in a layer package).
2. The implementation: [Moderato.EntityFrameworkCore.Files](Moderato.EntityFrameworkCore.Files.md).

## Use
|Type|Meaning|
|-|-|
|`FileUpload(purpose)`|What one upload action accepts: `Container`, `Folder`, `MaxSize`, `Types`, `Transfer` (`ThroughApp` default, `DirectToStorage`)|
|`FileType`|Content type + extensions: `Pdf`, `Png`, `Jpeg`, `Webp`, `Xlsx`, `Docx`, or `new("text/csv", "csv")`|
|`10.Megabytes`|Also `Kilobytes`, `Gigabytes`; bytes as `long`|
|`FileOwner.Of(entityType, id)`|The entity a file belongs to|
|`StoredFile`|A file's ID, name, content type, size, hash, state, uploader|
|`IFiles` (keyed by module)|`PickUpAsync`, `Remove`, `RemoveAll`, `FindAsync`, `DownloadAsync`|
|`IFileUploads` (keyed by module)|`StartAsync`, `WriteAsync`, `CompleteAsync`, `FindAsync`: behind `MapFileUpload`; call it yourself only for an own protocol|
|`FileDownload`|Union of `FileContent`, `FileRedirect`, `FileMissing`|

|Error|Status|When|
|-|-|-|
|`FileErrors.Unknown`|422|The action names a file this user did not upload for it, or that is used elsewhere|
|`FileErrors.NotClean`|409|Not scanned yet, or not clean|
|`NotFound`|404|No such upload of this user, or expired|
|`InvalidName` · `Empty` · `TooLarge` · `TypeNotAllowed` · `SizeMismatch`|400|The upload breaks a limit|
|`NotUploaded` · `AlreadyUploaded`|409|Completed without content · content sent twice|

Codes `files.*`, translated in en, nl, fr, de.

## Rules
- `IFiles` and `IFileUploads` check no permissions.
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md)
