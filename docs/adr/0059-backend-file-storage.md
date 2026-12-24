# ADR-0059: File storage: one upload zone, scan before use, access checked by the owning module

Accepted · backend · 2026-12-23

## Context
- The framework has nothing for files (#325). Files touch security, tenancy and cost, so the shape is settled before the packages are built.
- A storage link (Azure SAS, S3 presigned URL) works for whoever holds it, and breaks when the app moves to another provider.
- Scanners such as Defender for Storage answer later, often after the request; they can time out or stop at a monthly cap.
- Only the owning module knows who may see its data (ADR-0049).

## Decision
**Packages**
- Blob port (bytes in and out by key) with adapters file system, S3 (`AWSSDK.S3`) and Azure Blob (`Azure.Storage.Blobs`), each its own opt-in package. Both SDKs approved by the owner (ADR-0006), each only in its adapter.
- One files package holds the files table, upload zone, scan flow and cleanup. Any module can host it on its own DbContext; the central Files module is just a module hosting that package. Handler code is the same in both setups, only the registration differs.

**One definition per upload action, in code**
- Purpose, container, folder, maximum size, allowed types:
```csharp
public static readonly FileUpload Floorplan = new("events.floorplan")
{
    Container = "documents", Folder = "floorplans", MaxSize = 10.Megabytes, Types = [Pdf, Png],
};
events.MapFileUpload("/{id}/floorplan/upload", Floorplan).RequireAuthorization(EventPermissions.Edit);
```
- Size and types also exist globally: the global limit is the ceiling, an action can only be stricter. Types are allow lists.
- The framework builds the path (tenant / folder / file id), never a handler. The file record keeps it, so a changed folder only affects new files.

**Upload: always the same steps**
1. The action's module starts the upload; its limits and purpose are stored in the file record. The browser never sends limits; no signed token.
2. The file goes to the temporary upload zone, through the app or directly to storage with a signed URL (file system: through the app), and is checked against the record, including real format against extension (magic bytes; Office files as ZIP): a renamed file is refused at once, with any scanner.
3. Scan. The UI shows upload and scan progress.
4. The action picks up the file by id: only a `Clean` file, uploaded by this user, for this purpose. The pick-up is a message through the outbox, saved in the same transaction as the action.
5. Files no action picked up are cleaned up. The pick-up lands seconds later, so cleanup waits long enough (for example 24 hours).

**Scanning**
- States: `Pending` → `Scanning` → `Clean` / `Infected` / `ScanFailed`. Only `Clean` is usable. The framework's record is the verdict, not storage tags; it stores the signature version.
- Infected: to the container `quarantine`, kept 30 days (adjustable) as evidence, security audit; administrators are alerted through a metric and an error log.
- Defender: the index tags of the blob are read once as its answer, not kept as the verdict. No Event Grid: that needs a public endpoint or another SDK. Only Defender may write tags; the upload link cannot.
- A verdict counts only for the accepted bytes: content in the zone is written once and never replaced, and after a clean answer its SHA-256 must still match, else `ScanFailed`.
- Fail closed: scanner down or late → retries, then `ScanFailed`. Deadline 15 minutes, adjustable per action.
- Scanner port with adapters: Defender for Storage, an explicit "none", and Dev (EICAR; Development and Testing only). An app with uploads does not start without a choice, in any environment. ClamAV and GuardDuty fit the port and come later (#336).

**Access**
- Download = the owning module's own endpoint (`/events/42/floorplan`): it checks the resource rule on every click (no access = 404), and the download is audited. The link is permanent, survives a change of provider and is useless to others.
- Until the action is saved, only the uploader has rights: follow progress and use the file in the action. No opening, with one exception: a server-side preview of images, for the uploader, after a clean scan. SVG has no preview: it can hold script.

**Delivery and containers, set in the host**
- The storage port returns a union: file content (the app streams it) or a redirect to a short-lived storage link. Set per container, no default: the app does not start without a choice. Storage in a private network needs streaming.
- Each module or file type can have its own container; the host maps the container name to real storage.
- Tenants follow the database isolation: shared database = a folder per tenant in a shared container; own database = own container or account (designed, built with #274).
- The host chooses who creates containers: `Check` (infrastructure or the tenant step creates them, the app stops when one is missing) or `Create` (the app creates what is missing). No default: the app does not start without a choice.

## Rejected
|Alternative|Why|
|-|-|
|Hand out storage links|Work for anyone, break on a provider change|
|Short-lived app link bound to a user|Dead bookmarks; access taken away still works until expiry; checking every click is simpler|
|Files module asks the owner's rule back|Callback into other modules; a forgotten rule is a hole|
|File in the same request as the action|Clashes with asynchronous scanners; a second way to build|
|Limits in a signed token|Keys and expiry to manage; a record is needed anyway|
|Direct claim inside one module, message for the central one|Two behaviours; moving would change handler code|
|Storage tags as the verdict|Anyone with tag rights can change them|

## Consequences
- #326 builds the port and adapters, #327 records, upload and pick-up, #328 scanning, #330 the upload component and the preview.
- One download endpoint per kind of file; a helper keeps it short.
- With redirect, someone who copies the storage link can use it until it expires.
- `Create` needs rights to create storage in production.
- Both container modes, and hosting in a module as well as central, are covered by tests.
