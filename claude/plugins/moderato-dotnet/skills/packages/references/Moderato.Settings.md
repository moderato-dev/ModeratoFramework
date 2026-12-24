# Moderato.Settings

A module's settings as layered native options: code → configuration → platform → tenant (ADR-0058). Works without the settings module: then code and configuration only.

## Install
`<PackageReference Include="Moderato.Settings" />` (or via `Moderato.Layer.Module`), then `services.AddSettings<T>(section, …)` in the module's `Install`.

## Use
<!-- snippet: setting-registration -->
```csharp
// Banking.Module/BankingModule.cs
services.AddSettings<AccountLimitSettings>(AccountLimitSettings.Section, settings => settings
    .Setting(s => s.MaxAccountsPerCustomer, SettingLayer.Platform, SettingLayer.Tenant)
    .Limit(
        s => s.MaxAccountsPerCustomer,
        SettingLimit.Range(1, AccountLimitSettings.HighestMaxAccountsPerCustomer))
    .ChangedWith(SettingLayer.Platform, BankingPermissions.SettingsManagePlatform)
    .ChangedWith(SettingLayer.Tenant, BankingPermissions.SettingsManageTenant));
```
<!-- /snippet -->

|API|Meaning|
|-|-|
|`AddSettings<T>(section, define)`|Binds the section, registers the definitions, validates on start; returns the native `OptionsBuilder<T>` (`.Validate`, `.ValidateDataAnnotations`)|
|`SettingsBuilder<T>.Setting(s => s.X, layers)`|A setting: type and default come from the property; `layers` = who may change it|
|`SettingsBuilder<T>.Limit(s => s.X, limit)`|What every layer must stay within; the default must fit|
|`SettingsBuilder<T>.OnlyLoweredByTenants(s => s.X)`|The value of the platform is the highest a tenant may use, also when the platform lowers it later; number or `TimeSpan`|
|`SettingsBuilder<T>.ChangedWith(layer, permission)`|The permission of a layer; required for every layer in use|
|`SettingsDefinition(<T>)` · `SettingDefinition`|The definitions in the container: key, type, layers, limit, permissions; for the store and admin screens|
|`SettingsDefinition<T>.Check(services, layer, scope, changes)`|Checks a change against limits, locks and validation; returns the `SettingsUpdate` to store|
|`ISettingValueSource`|Port of the runtime layers: synchronous `Find(layer, scope, key)`, `FindLimit(…)` (`StoredSettingLimit`) + `GetReloadToken()`. Implemented by [Moderato.Modules.Settings](Moderato.Modules.Settings.md)|
|`ISecretStore`|Port of the secret values: `SetAsync`, `FindAsync`, `DeleteAsync` by name, a singleton. Adapters: [Azure Key Vault](Moderato.Settings.AzureKeyVault.md), the database of [Moderato.Modules.Settings](Moderato.Modules.Settings.md)|
|`services.AddSecretStore(provider => …)`|Registers an own `ISecretStore`; a second store throws|

## Behaviour
|Case|Result|
|-|-|
|`IOptionsSnapshot<T>.Value`|The scope's tenant; the same instance during the scope|
|`IOptionsMonitor<T>.Get(tenantId.ToString())` · `.CurrentValue`|That tenant · the platform. The options name is the tenant ID, so the native cache is per tenant; another name throws|
|`IOptions<T>.Value`|Throws: it would never change|
|Key in the section that is no setting, wrong type, outside the limit in code, invalid value|The host does not start|
|Property without definition, layer without permission, default outside its limit, key over 190 characters, layer that is only modelled|Exception at registration|
|Stored value outside a limit, or below a lock|Not used: nearest allowed or inherited value; the locking layer's value|
|Secret setting and no secret store|The host does not start|
|Secret in the configuration|A reference to its key; an error about it never shows the value|
|Stored value of a removed setting, a changed type or a layer no longer allowed|Ignored, logged|

## Rules
- [Settings](../../dotnet-backend/references/settings.md) · [Secret settings](../../dotnet-backend/references/settings-secrets.md)
