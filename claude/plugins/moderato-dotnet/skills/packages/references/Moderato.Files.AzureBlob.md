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

## Rules
- Role for the app identity: *Storage Blob Data Contributor* on the storage account. On a container only, `Redirect` also needs *Storage Blob Delegator* on the account: links are signed with a user delegation key, fetched once per few hours.
- Bicep: `allowSharedKeyAccess: false`, `allowBlobPublicAccess: false`. Containers the app creates are private.
- `FileTransfer.DirectToStorage`: a CORS rule on the storage account for the app's origin, method `PUT`, headers `content-type,x-ms-blob-type`. The link creates, never overwrites.
- Storage behind a private endpoint: `Delivery` `Stream`; a browser cannot reach the link.
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md) · [Azure Bicep](../../../../moderato-azure/skills/azure-bicep/SKILL.md)
