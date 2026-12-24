# Moderato.Settings.AzureKeyVault

Keeps the values of secret settings in Azure Key Vault (ADR-0058); the settings hold only references.

## Install
1. `<PackageReference Include="Moderato.Settings.AzureKeyVault" />` in the host.
2. `builder.Services.AddAzureKeyVaultSecretStore()`: the host's one secret store, a second one throws.
3. A `TokenCredential` in DI (`ManagedIdentityCredential` from `Azure.Identity`) with the role **Key Vault Secrets Officer** on the vault.

## Use
<!-- snippet: secret-store-chosen-in-code -->
```csharp
// Banking.Host/Program.cs — The values of secret settings. The vault is first called for a key an admin set: one in user secrets needs none.
builder.Services.AddAzureKeyVaultSecretStore();
```
<!-- /snippet -->

## Configure
|Setting (`Moderato:Settings:AzureKeyVault:…`)|Default|Meaning|
|-|-|-|
|`VaultUri`|—|Required: `https://<vault>.vault.azure.net/`|
|`NamePrefix`|`setting`|Start of every secret name. Apps or environments that share a vault need different ones; one vault each is better|
|`Credential`|the host's `TokenCredential`|Code only: `AddAzureKeyVaultSecretStore(o => o.Credential = …)`|

## Behaviour
|Case|Result|
|-|-|
|No `VaultUri`|The host does not start|
|Vault unreachable or no rights|The change fails and nothing is changed; the host itself starts|
|Name in the vault|`<prefix>-<hash>`; the tag `moderato-setting` names the layer, tenant and key|
|Replace|A new version; the vault keeps the older ones|
|Remove|A soft delete: the vault keeps it for its retention period. Setting it again recovers it first, which can take some seconds|
|Limit|25 KB per value (Key Vault)|

## Rules
- [Secret settings](../../dotnet-backend/references/settings-secrets.md)
