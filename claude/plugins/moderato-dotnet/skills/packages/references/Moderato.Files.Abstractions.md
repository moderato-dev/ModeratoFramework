# Moderato.Files.Abstractions

What a module's handlers and endpoints see of files: the upload definition, `IFiles`, `IFileUploads` and their errors (ADR-0059). How to build with it: [Files](../../dotnet-backend/references/files.md).

## Install
1. `<PackageReference Include="Moderato.Files.Abstractions" />` in `<M>.Application` (not in a layer package).
2. The implementation: [Moderato.EntityFrameworkCore.Files](Moderato.EntityFrameworkCore.Files.md).

## Use
|Type|Meaning|
|-|-|
|`FileUpload(purpose)`|What one upload action accepts: `Container`, `Folder`, `MaxSize`, `Types`, `ScanDeadline` (15 minutes), `Transfer` (`ThroughApp` default, `DirectToStorage`)|
|`FileType`|Content type + extensions: `Pdf`, `Png`, `Jpeg`, `Webp`, `Xlsx`, `Docx`, or `new("text/csv", "csv")`. `Signatures`: how the content must start; without one, programs and the known types are refused. `Docx` and `Xlsx` are checked as ZIP|
|`10.Megabytes`|Also `Kilobytes`, `Gigabytes`; bytes as `long`|
|`FileOwner.Of(entityType, id)`|The entity a file belongs to|
|`StoredFile`|A file's ID, name, content type, size, hash, state, uploader; `HasPreview`: a clean image browsers show|
|`IFiles` (keyed by module)|`PickUpAsync`, `Remove`, `RemoveAll`, `FindAsync`, `DownloadAsync`|
|`IFileUploads` (keyed by module)|`StartAsync`, `WriteAsync`, `CompleteAsync`, `FindAsync`, `PreviewAsync`: behind `MapFileUpload`; call it yourself only for an own protocol|
|`FileDownload`|Union of `FileContent`, `FileRedirect`, `FileMissing`|

|Error|Status|When|
|-|-|-|
|`FileErrors.Unknown`|422|The action names a file this user did not upload for it, or that is used elsewhere|
|`FileErrors.NotClean`|409|Not scanned yet, malware, or the scan failed: the text says which|
|`NotFound`|404|No such upload of this user, or expired|
|`InvalidName` · `Empty` · `TooLarge` · `TypeNotAllowed` · `SizeMismatch`|400|The upload breaks a limit|
|`ContentMismatch`|400|The content is not of the type of the extension: a renamed file|
|`NotUploaded` · `AlreadyUploaded`|409|Completed without content · content sent twice|

Codes `files.*`, translated in en, nl, fr, de.

## Rules
- `IFiles` and `IFileUploads` check no permissions.
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md)
