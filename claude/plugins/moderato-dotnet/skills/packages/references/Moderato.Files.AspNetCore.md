# Moderato.Files.AspNetCore

The upload endpoints of an action and the answer of a download endpoint (ADR-0059). How to build with it: [Files](../../dotnet-backend/references/files.md).

## Install
1. `<PackageReference Include="Moderato.Files.AspNetCore" />` in `<M>.Api` (not in a layer package).
2. The module registers its files: [Moderato.Files.EntityFrameworkCore](Moderato.Files.EntityFrameworkCore.md).

## Use
```csharp
app.MapFileUpload("/{id}/floorplan/upload", EventFiles.Floorplan).RequireAuthorization(EventPermissions.Edit);
```

|Endpoint|Does|
|-|-|
|`POST <pattern>` `{ fileName, size }`|Starts: `{ fileId, expiresAt, location, headers }`. `location` `null` = send to the app|
|`PUT <pattern>/{fileId}/content`|The raw bytes, any content type; streamed, no request timeout|
|`PUT <location>` with `headers`|`DirectToStorage`: straight to the storage, without cookies|
|`POST <pattern>/{fileId}/complete`|Only after a direct upload: checks the content|
|`GET <pattern>/{fileId}`|`{ fileId, name, size, state, hasPreview }`, for the uploader only: `Pending` → `Scanning` → `Clean`, `Infected` or `ScanFailed`; poll until the last three|
|`GET <pattern>/{fileId}/preview`|The image itself, for the uploader only, after a clean scan and until the action picks it up (`hasPreview`: PNG, JPEG, WebP, GIF, AVIF; never SVG); else 404|

- The body limit of the content endpoint is the definition's `MaxSize`, instead of the host's 1 MiB.
- Operation names come from the purpose: `events.floorplan` → `StartEventsFloorplanUpload`.
- `Task<DeliveredFile?>.ToFileResult()`: streams the file as attachment, redirects to the storage link, or 404 for `null`. No request timeout, as the upload.
- A link or `<img>` opens the download and the preview: both carry `OpenedByBrowserMetadata`, so the BFF asks no `X-CSRF` ([Moderato.AspNetCore.Bff](Moderato.AspNetCore.Bff.md)).
- Frontend: `FileUploadField` and `FileList`, see [Files](../../dotnet-backend/references/files.md) step 5.

## Rules
- `RequireAuthorization` on the returned group: it has no rule of its own.
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md) · [API](../../dotnet-backend/references/api.md)
