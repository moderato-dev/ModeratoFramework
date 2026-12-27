# Moderato.Settings.Abstractions

What a handler uses to change a module's settings (ADR-0058). Reading needs no Moderato type: `IOptionsSnapshot<T>`.

## Install
`<PackageReference Include="Moderato.Settings.Abstractions" />` (or via `Moderato.Layer.Application`). Registered by `AddSettings<T>` ([Moderato.Settings](Moderato.Settings.md)).

## Use
<!-- snippet: change-settings-handler -->
```csharp
// Banking.Application/Accounts/ChangeAccountLimitsHandler.cs
public sealed record ChangeAccountLimitsCommand(SettingLayer Layer, ChangeAccountLimitsRequest Request);

public sealed class ChangeAccountLimitsHandler(
    ISettingsWriter settings,
    IAuditScopeFactory audits
) : ICommandHandler<ChangeAccountLimitsCommand, Result<ChangeSettingsError>>
{
    public async Task<Result<ChangeSettingsError>> HandleAsync(
        ChangeAccountLimitsCommand command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.account-limits.changed");

        return await settings.ChangeAsync<AccountLimitSettings>(
            command.Layer,
            change =>
            {
                if (command.Request.MaxAccountsPerCustomer is { } maximum)
                    change.Set(s => s.MaxAccountsPerCustomer, maximum);
                else
                    change.Reset(s => s.MaxAccountsPerCustomer); // follow the layer below again
            },
            cancellationToken);
    }
}
```
<!-- /snippet -->

|Type|Meaning|
|-|-|
|`ISettingsWriter.ChangeAsync<TSettings>(layer, change, cancellationToken)`|Stores the changes in one layer, all or nothing, audited. `UnauthorizedAccessException` without the layer's permission; `InvalidOperationException` when the layer does not fit the scope (platform inside a tenant, tenant outside one)|
|`SettingChanges<T>`: `Set(s => s.X, value)` · `Reset(s => s.X)`|New value · back to the layer below|
|`SettingChanges<T>`: `Limit(s => s.X, limit)` · `RemoveLimit` · `Lock` · `Unlock`|What this layer and the ones after it may set|
|`SettingChanges<T>.Correct(s => s.X, SettingCorrection)`|What happens to tenants' values that no longer fit: `Nearest` or `Reset`|
|`ISettingsWriter.CountTenantsToCorrectAsync<TSettings>(change, cancellationToken)`|How many tenants have a value that would no longer fit; stores nothing|
|`SettingChanges<T>`: `All` · `Limits`|The collected `SettingChange`s · `SettingLimitChange`s|
|`SettingLimit`: `Range` · `AtLeast` · `AtMost` · `OneOf`|A limit, in the type of the property|
|`ISettingInspector.Inspect((T s) => s.X)`|`SettingState<TValue>` for a screen: `Value`, `SetIn`, `LockedBy`, `IsLocked`, `Limit`|
|`SettingState<T>.ToOrigin()`|`SettingOrigin` for the response: who set the value, who locked it|
|`SetSecret(s => s.X, value)`|Sets or replaces a secret setting; the value goes to the secret store. `Set` refuses a secret|
|`SecretReference`|Type of a secret setting (nullable): name and version, never the value|
|`ISecretReader.ReadAsync(reference, cancellationToken)`|The value, from the store or the configuration; singleton. `InvalidOperationException` when it is gone|
|`SecretValue`|A new secret inside a `SettingChange`; hidden in logs and JSON, `Reveal()` is for the store|
|`SettingLayer`|`Code`, `Configuration`, `Platform`, `Plan`, `Tenant`, `Unit`, `User`, weak to strong. Changeable now: `Platform`, `Tenant`|
|`ChangeSettingsError`|Union of `SettingsErrors`: `Invalid`, `OutsideLimit`, `LimitWidened` (kind `InvalidError`), `Locked` (`By`), `CorrectionRequired` (`Tenants`), `NotChangeable` (no settings module; kind `StateConflictError`)|
|`SettingProperty.NameOf(s => s.X)`|Property name of a setting expression|

## Rules
- [Settings](../../dotnet-backend/references/settings.md) · [Secret settings](../../dotnet-backend/references/settings-secrets.md)
