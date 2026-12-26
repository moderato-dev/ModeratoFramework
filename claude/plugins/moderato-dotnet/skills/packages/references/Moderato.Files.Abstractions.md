# Moderato.Files.Abstractions

What a module's handlers and endpoints see of files: the upload definition, `IFiles`, `IFileUploads` and their errors (ADR-0059). How to build with it: [Files](../../dotnet-backend/references/files.md).

## Install
1. `<PackageReference Include="Moderato.Files.Abstractions" />` in `<M>.Application` (not in a layer package).
2. The implementation: [Moderato.EntityFrameworkCore.Files](Moderato.EntityFrameworkCore.Files.md).

## Use
|Type|Meaning|
|-|-|
|`FileUpload(purpose)`|What one upload action accepts: `Container`, `Folder`, `MaxSize`, `Types`, `ScanDeadline` (15 minutes), `Transfer` (`ThroughApp` default, `DirectToStorage`), `Variants`|
|`FileVariant(name, maxWidth, maxHeight)`|A named WebP size of an image, made after the pick-up (`thumbnail`, `card`)|
|`FileType`|Content type + extensions: `Pdf`, `Png`, `Jpeg`, `Webp`, `Xlsx`, `Docx`, or `new("text/csv", "csv")`. `Signatures`: how the content must start; without one, programs and the known types are refused. `Docx` and `Xlsx` are checked as ZIP|
|`10.Megabytes`|Also `Kilobytes`, `Gigabytes`; bytes as `long`|
|`FileOwner.Of(entityType, id)`|The entity a file belongs to|
|`StoredFile`|A file's ID, name, content type, size, hash, state, uploader; `HasPreview`: a clean image browsers show|
|`IFiles` (keyed by module)|`PickUpAsync`, `Remove`, `RemoveAll`, `FindAsync`, `DownloadAsync`, `DownloadVariantAsync`|
|`IFileUploads` (keyed by module)|`StartAsync`, `WriteAsync`, `CompleteAsync`, `FindAsync`, `PreviewAsync`: behind `MapFileUpload`; call it yourself only for an own protocol|
|`FileDownload`|Union of `FileContent`, `FileRedirect`, `FileMissing`|

|Error|Status|When|
|-|-|-|
|`FileErrors.Unknown`|422|The action names a file this user did not upload for it, or that is used elsewhere|
|`FileErrors.NotClean`|409|Not scanned yet, malware, or the scan failed: the text says which|
|`NotFound`|404|No such upload of this user, or expired|
|`InvalidName` · `Empty` · `TooLarge` · `TypeNotAllowed` · `SizeMismatch`|400|The upload breaks a limit|
|`ContentMismatch`|400|The content is not of the type of the extension: a renamed file|
|`ImageTooLarge`|400|An upload with `Variants` holds more than 50 million pixels: refused when the content arrives (the old file stays)|
|`NotUploaded` · `AlreadyUploaded`|409|Completed without content · content sent twice|

Codes `files.*`, translated in en, nl, fr, de.

## Image variants
```csharp
public static readonly FileUpload Avatar = new("identity.avatar")
{
    Container = "avatars", Folder = "avatars", MaxSize = 2.Megabytes,
    Types = [FileType.Png, FileType.Jpeg, FileType.Webp],
    Variants = [new FileVariant("thumbnail", 96, 96)],   // fits the box, never grows
};
```
- Sizes are named in code; a name that is not on the definition gives `null` (404), so the address cannot ask for a free size and nobody can make the server create endless versions.
- Made in the pick-up (a message handler, retried on a storage error), so only from a `Clean` file. Until then, or when the content is no image or holds more than 50 million pixels (checked on the header, before unpacking), `DownloadVariantAsync` gives `null`: show a placeholder. The file itself stays usable.
- Re-encoded as WebP: location, camera and other metadata do not survive; a phone photo is turned upright.
- Same access as the original (`DownloadVariantAsync` checks no more than `DownloadAsync` does: call it after your own access rule), not in the audit trail; deleted with the original (`Remove`, `RemoveAll`, owner deletion).
- Only PNG, JPEG and WebP types; the folder may not contain `--` (variants lie in `<folder>--<name>`). Library: SkiaSharp (MIT, free for commercial use; ImageSharp's split licence is not).

## Rules
- `IFiles` and `IFileUploads` check no permissions.
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md)
