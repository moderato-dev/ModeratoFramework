# Moderato.Files.AzureBlob

Keeps the files of [Moderato.Files](Moderato.Files.md) in Azure Blob Storage (`Azure.Storage.Blobs`).

## Install
1. `<PackageReference Include="Moderato.Files.AzureBlob" />` in the host.
2. `builder.AddModeratoFiles(files => files.UseAzureBlob())`.
3. Azure: `ServiceUri` + a `TokenCredential` in DI (`ManagedIdentityCredential`, Azure.Identity, in the host). Dev: `ConnectionStringName` → Azurite.

## Configure
|Setting (`Moderato:Files:AzureBlob:…`)|Default|Meaning|
|-|-|-|
|`ServiceUri` · `ConnectionStringName`|—|Exactly one: the account (`https://<account>.blob.core.windows.net`) with managed identity, or a connection string by name (dev)|
|`Accounts:<name>:ServiceUri` · `:ConnectionStringName`|—|The same for a named account|

`Credential` is code only. A wrong or missing setting stops the start.

## Malware scan
`files.UseAzureBlob().UseDefenderForStorage()` takes the verdict of Microsoft Defender for Storage from the blob index tags and keeps it in the file record.

|Infrastructure|Why|
|-|-|
|Defender for Storage with on-upload malware scanning, results in blob index tags|Without the tags every upload ends as `ScanFailed`; not possible with a hierarchical namespace|
|Exclude every container except `uploads`|Each file is scanned and paid once|
|Built-in soft delete of malicious blobs off|The framework moves them to `quarantine`|
|Right `Microsoft.Storage/storageAccounts/blobServices/containers/blobs/tags/read` for the app: a custom role|*Storage Blob Data Contributor* cannot read tags; *Owner* could also change them|
|Nobody else may write tags|A tag is the answer the framework reads|
|Monthly cap with an alert|Above the cap Defender stops scanning: uploads become `ScanFailed`, never clean|

Defender tells no malware name or signature version: those stay empty in the record (details: its alert in Defender for Cloud).

## Rules
- Role for the app identity: *Storage Blob Data Contributor* on the storage account. On a container only, `Redirect` also needs *Storage Blob Delegator* on the account: links are signed with a user delegation key, fetched once per few hours.
- Bicep: `allowSharedKeyAccess: false`, `allowBlobPublicAccess: false`. Containers the app creates are private.
- `FileTransfer.DirectToStorage`: a CORS rule on the storage account for the app's origin, method `PUT`, headers `content-type,x-ms-blob-type`. The link creates, never overwrites.
- Storage behind a private endpoint: `Delivery` `Stream`; a browser cannot reach the link.
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md) · [Azure Bicep](../../../../moderato-azure/skills/azure-bicep/SKILL.md)
