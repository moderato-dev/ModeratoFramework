# Moderato.Settings.Abstractions

What a handler uses to change a module's settings (ADR-0058). Reading needs no Moderato type: `IOptionsSnapshot<T>`.

## Install
`<PackageReference Include="Moderato.Settings.Abstractions" />` (or via `Moderato.Layer.Application`). Registered by `AddSettings<T>` ([Moderato.Settings](Moderato.Settings.md)).

## Use
<!-- snippet: change-settings-handler -->
```csharp
// Banking.Application/Accounts/ChangeAccountLimitsHandler.cs
public sealed class ChangeAccountLimitsHandler(
    ISettingsWriter settings
)
{
    public Task<Result<ChangeSettingsError>> HandleAsync(
        SettingLayer layer,
        ChangeAccountLimitsRequest request,
        CancellationToken cancellationToken) =>
        settings.ChangeAsync<AccountLimitSettings>(
            layer,
            change =>
            {
                if (request.MaxAccountsPerCustomer is { } maximum)
                    change.Set(s => s.MaxAccountsPerCustomer, maximum);
                else
                    change.Reset(s => s.MaxAccountsPerCustomer); // follow the layer below again
            },
            cancellationToken);
}
```
<!-- /snippet -->

|Type|Meaning|
|-|-|
|`ISettingsWriter.ChangeAsync<TSettings>(layer, change, cancellationToken)`|Stores the changes in one layer, all or nothing, audited. `UnauthorizedAccessException` without the layer's permission; `InvalidOperationException` when the layer does not fit the scope (platform inside a tenant, tenant outside one)|
|`SettingChanges<T>`: `Set(s => s.X, value)` · `Reset(s => s.X)` · `All`|New value · back to the layer below · the collected `SettingChange`s|
|`SettingLayer`|`Code`, `Configuration`, `Platform`, `Plan`, `Tenant`, `Unit`, `User`, weak to strong. Changeable now: `Platform`, `Tenant`|
|`ChangeSettingsError`|Union of `SettingsErrors.Invalid` (`settings.invalid`, `Reason`) and `SettingsErrors.NotChangeable` (`settings.not-changeable`: the host has no settings module)|
|`SettingProperty.NameOf(s => s.X)`|Property name of a setting expression|

## Rules
- [Settings](../../dotnet-backend/references/settings.md)
