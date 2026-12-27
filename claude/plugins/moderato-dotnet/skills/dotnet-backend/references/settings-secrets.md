# Secret settings (ADR-0058)

A password or key that a platform or tenant admin sets while the app runs, such as a tenant's own SMTP password. First read [settings.md](settings.md): layers, permissions and changes work the same. A secret only a deploy changes: plain options, from Key Vault or user secrets.

## Rule
The setting holds a reference. The value lies in the host's secret store, is read where it is used, and is never returned, logged or put in a message.

## Define
<!-- snippet: secret-setting-definition -->
```csharp
// Banking.Application/Customers/SanctionsSettings.cs
public sealed class SanctionsSettings
{
    public const string Section = "Banking:Sanctions";

    // a reference, never the key itself; null = not set
    public SecretReference? ApiKey { get; set; }
}
```
<!-- /snippet -->

<!-- snippet: secret-setting-registration -->
```csharp
// Banking.Module/BankingModule.cs
services.AddSettings<SanctionsSettings>(SanctionsSettings.Section, settings => settings
    .Setting(s => s.ApiKey, SettingLayer.Tenant)
    .ChangedWith(SettingLayer.Tenant, BankingPermissions.SettingsManageTenant));
```
<!-- /snippet -->
- The type `SecretReference?` makes it a secret; always nullable, `null` = not set. One property per secret.
- A secret has no limit; `Lock` works as for every setting.
- `.Validate(...)` sees only whether it is set. Check the value itself in the request (`[Required]`, length).

## Set, replace, remove
<!-- snippet: set-secret-handler -->
```csharp
// Banking.Application/Customers/SetSanctionsApiKeyHandler.cs
public sealed class SetSanctionsApiKeyHandler(
    ISettingsWriter settings,
    IAuditScopeFactory audits
) : ICommandHandler<SetSanctionsApiKeyRequest, Result<ChangeSettingsError>>
{
    public async Task<Result<ChangeSettingsError>> HandleAsync(
        SetSanctionsApiKeyRequest command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.sanctions.api-key-set");

        return await settings.ChangeAsync<SanctionsSettings>(
            SettingLayer.Tenant,
            change => change.SetSecret(s => s.ApiKey, command.ApiKey),   // sets or replaces it
            cancellationToken);
    }
}
```
<!-- /snippet -->
- Remove: `change.Reset(s => s.ApiKey)`; the tenant then follows the platform's secret again.
- Write-only: a response says whether it is set (`IsApiKeySet = settings.Value.ApiKey is not null`), never the value or a masked part of it.
- Form field: `SecretSettingField` ([settings-screens.md](../../../../moderato-react/skills/react-frontend/references/settings-screens.md)): empty means "unchanged", removing is its own action.
- The audit record shows who changed it and when, with references instead of values.

## Read
<!-- snippet: secret-setting-read -->
```csharp
// Banking.Infrastructure.Sanctions/SanctionsScreeningClient.cs
private async Task AuthenticateAsync(HttpRequestMessage request, CancellationToken cancellationToken)
{
    if (settings.Value.ApiKey is not { } apiKey)
        return;   // not set: the call goes without a key

    // read where it is used; never kept, logged or returned
    request.Headers.Authorization = new AuthenticationHeaderValue(
        "Bearer",
        await secrets.ReadAsync(apiKey, cancellationToken));
}
```
<!-- /snippet -->
- `ISecretReader` asks the store on every read. Do not keep the value; a client that is expensive to build may be cached per `SecretReference` (another `Version` after every change by an admin).
- A value in configuration (`Banking:Sanctions:ApiKey` in user secrets) is the starting default, as for every setting; reading it does not call the store.

## Host: choose the store
No default: a host with a secret setting and no store does not start.

|Store|Use when|Add|
|-|-|-|
|Azure Key Vault|The app runs in Azure|`services.AddAzureKeyVaultSecretStore()` ([Moderato.Settings.AzureKeyVault](../../packages/references/Moderato.Settings.AzureKeyVault.md))|
|Database, encrypted|On-premises without a vault|`settings.UseDatabaseSecretStore()` in `AddSettingsModule`, plus a protected key ring ([Moderato.Modules.Settings](../../packages/references/Moderato.Modules.Settings.md#secrets-in-the-database))|
|Own adapter|Another vault|Implement `ISecretStore`, `services.AddSecretStore(provider => new …)`; test set, replace, read, delete, set again after a delete, and two tenants|

<!-- snippet: secret-store-chosen-in-code -->
```csharp
// Banking.Host/Program.cs — The values of secret settings. The vault is first called for a key an admin set: one in user secrets needs none.
builder.Services.AddAzureKeyVaultSecretStore();
```
<!-- /snippet -->

Every host that installs the module needs the same store (web host and worker). Tests: a module host keeps secrets in memory; an app fixture uses `factory.ReplaceService<ISecretStore>(new InMemorySecretStore())`.
