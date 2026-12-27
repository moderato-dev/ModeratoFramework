# Settings an admin can change (ADR-0058)

## Which kind of value
|Value|Use|
|-|-|
|Differs per environment, changed by a deploy|Plain options ([platform.md](platform.md#configuration-and-di))|
|A platform or tenant admin changes it while the app runs|A setting: `AddSettings<T>` (this page)|
|Fixed business rule|Constant in `Domain.Shared`|
|A password or key an admin sets|A secret setting: a reference, the value in a secret store ([settings-secrets.md](settings-secrets.md))|
|A secret only a deploy changes|Plain options, from Key Vault or user secrets|

## Layers
Code → configuration → platform → tenant; the last layer that has a value wins. Example: code 5, `appsettings` 6, platform 4, tenant 8 → that tenant gets 8, the others 4.
- Configuration is a starting default; it cannot pin a value.
- Plan, unit and user are modelled only: defining a setting for them fails at registration.
- Host without tenants: no tenant layer. Host without the settings module: code and configuration only.

## Define (Application, module)
<!-- snippet: setting-definition -->
```csharp
// Banking.Application/Accounts/AccountLimitSettings.cs
public sealed class AccountLimitSettings
{
    public const string Section = "Banking:AccountLimits";
    public const int HighestMaxAccountsPerCustomer = 100;

    // the initial value is the default in code
    public int MaxAccountsPerCustomer { get; set; } = AccountConstants.MaxAccountsPerCustomer;
}
```
<!-- /snippet -->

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
- Every settable property is defined; a key in the section that is no setting, or a value of the wrong type, stops the host at start.
- Every layer a setting lists needs its permission: one for the platform, one for the tenant, named `<module>.settings.manage-platform` / `.manage-tenant`. Only platform operators get the platform one.
- The key is the configuration path (`Banking:AccountLimits:MaxAccountsPerCustomer`) and is stored: a renamed property or section needs a data migration, else the stored values are ignored.
- One value's range or choices: `.Limit(...)`, not `.Validate`. `.Validate(...)` and data annotations are for rules over more settings; both hold for every layer and are checked again on a change, a reset included.

## Limits and locks
|Who|How|
|-|-|
|The module, in code|`.Limit(s => s.X, SettingLimit.Range(1, 50))`; also `AtLeast`, `AtMost`, `OneOf(...)` (a list setting: its allowed items)|
|An admin, in a layer|`change.Limit(s => s.X, limit)` · `RemoveLimit` · `Lock` · `Unlock`, in the same `ChangeAsync` as the values|

- A tenant may only lower the platform's value (calls per minute): `.OnlyLoweredByTenants(s => s.X)` in code; no limit to set by the platform admin.
- A limit holds for the layer itself and the ones after it; a layer can only narrow what is above it. A setting with a limit always has a value: `null` never fits.
- `Lock`: later layers follow this layer's value. Their own values stay stored and count again after `Unlock`.
- The value in use always fits, also when the stored one does not: a number or `TimeSpan` becomes the nearest allowed value, a choice or list the inherited one.
- Tightened by the platform: first ask `ISettingsWriter.CountTenantsToCorrectAsync(change)` with the same full change as the save, `Set`/`Reset` included: a stored platform value above the new limit is otherwise refused (`settings.outside-limit`). Tenants above it need `change.Correct(s => s.X, SettingCorrection.Nearest)` (number or duration with a range) or `.Reset`, else `settings.correction-required` (not for a change that keeps the limit, e.g. a lock). A job corrects them within 5 minutes, audited.
- Tightened in code: add the same choice, once, to the app's Migrator, after `.AddSettings()`: `.CorrectSettings("2026-12-24 fewer seats", "Reservations:Orders:MaxSeatsPerOrder", SettingLimit.AtMost(6), SettingCorrection.Nearest)`. Never rename or reuse the name.
- A tenant's limit or lock is for its users; it takes effect with the user layer (not built yet).

## Read
Native options; a module never references `Moderato.Modules.Settings`.
|Where|Use|
|-|-|
|Handler, subscriber, job|`IOptionsSnapshot<T>.Value`: the values of the scope's tenant, the same for the whole scope|
|Singleton|`IOptionsMonitor<T>.Get(tenantId.ToString())`; `.CurrentValue` is the platform's value|
|Screen of an admin|`ISettingInspector.Inspect((MySettings s) => s.X)`: `Value`, `SetIn` (layer), `IsLocked` + `LockedBy`, `Limit`. `.ToOrigin()` = who set and locked it, for the response; the screen: `react-frontend` [settings-screens.md](../../../../moderato-react/skills/react-frontend/references/settings-screens.md)|
|Never|`IOptions<T>` (would not follow a change: `.Value` throws)|

The domain gets the value as an argument, never the options: `Account.Open(customer, openAccounts, limits.Value.MaxAccountsPerCustomer, …)` ([example-application-api.md](example-application-api.md)).

## Change
Each module has its own endpoints: no generic settings endpoint. One handler serves both layers:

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

The platform's endpoint; the tenant's one has the tenant layer and permission, and no `SkipTenantResolution()`:

<!-- snippet: change-platform-settings-endpoint -->
```csharp
// Banking.Api/Accounts/ChangePlatformAccountLimitsEndpoint.cs
public sealed class ChangePlatformAccountLimitsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/platform/settings/account-limits",
            (
                [FromBody] ChangeAccountLimitsRequest request,
                [FromServices] ChangeAccountLimitsHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new ChangeAccountLimitsCommand(SettingLayer.Platform, request),
                    cancellationToken).ToNoContent(
                    error => error switch
                    {
                        SettingsErrors.Invalid e => Problems.Validation(e, nameof(request.MaxAccountsPerCustomer)),
                        SettingsErrors.OutsideLimit e => Problems.Validation(e, nameof(request.MaxAccountsPerCustomer)),
                        _ => Problems.From(error),
                    }))
           .WithName("ChangePlatformAccountLimits")
           .WithSummary("Changes the default account limits of every tenant.")
           .RequireAuthorization(BankingPermissions.SettingsManagePlatform)
           .SkipTenantResolution() // the platform layer belongs to no tenant
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
```
<!-- /snippet -->
- `ISettingsWriter` checks the layer's permission too and saves on its own: all changes of one call or none. Call it outside the module's own transaction. Only a signed-in user changes settings; a job or message is refused.
- Errors, 400 on the field: `settings.invalid`, `settings.outside-limit`, `settings.limit-widened`; 409: `settings.locked`, `settings.correction-required`, `settings.not-changeable` (the host has no settings module). Audited by the settings module: entity types `setting` and `setting-limit`, ID `Tenant/<key>` or `Platform/<key>`, old and new value.

## Host
1. `builder.AddSettingsModule(s => s.UseSqlServerConnectionString("Settings", fallbackName: "Default"))` ([Moderato.Modules.Settings](../../packages/references/Moderato.Modules.Settings.md)).
2. `.AddSettings()` in the Migrator, before the host starts: it loads the stored values first.
3. List `SettingsModule.ModuleName` in `AuditedModules(...)`, else the audit records are not stored.
4. The host has a jobs runtime (`AddModeratoJobs`), else it does not start. Tests that start the host without a database: `Moderato:Settings:Refresh:IsEnabled` = `false`.
5. The instance that makes a change uses it at once, the others within `Moderato:Settings:Refresh:Interval` (5 s). Do not cache a setting yourself.
