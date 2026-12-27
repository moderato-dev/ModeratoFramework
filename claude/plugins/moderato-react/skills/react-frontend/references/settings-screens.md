# Settings screens (ADR-0058)

Two places with the same look, one page each from the shell:
|Place|Address|Who|Holds|
|-|-|-|-|
|`tenantSettings([...])`|`/settings`|Admin of an organisation|What this organisation chose|
|`platformSettings([...])`|`/platform-settings`|Platform admin|Defaults, limits and locks for every organisation; an app without tenants uses only this one|

A module builds its section by hand and exports it; the app lists the sections, in the order it wants. Nothing appears by itself, no generated form. Values and permissions: `dotnet-backend` [settings.md](../../../../moderato-dotnet/skills/dotnet-backend/references/settings.md). Full example: Ticketing `src/web/features/backoffice/src/settings`.

## 1. Backend: the response of the section
Each setting goes with its `SettingOrigin` (`Moderato.Contracts`: `setIn`, `lockedBy`), mapped from `ISettingInspector.Inspect(...)`:

<!-- snippet: setting-origin-mapping -->
```csharp
// Banking.Application/Accounts/AccountLimitMappings.cs — what settings.Inspect((AccountLimitSettings s) => s.MaxAccountsPerCustomer) gave
public static class AccountLimitMappings
{
    public static AccountLimitsResponse ToResponse(this SettingState<int> maximum) => new()
    {
        MaxAccountsPerCustomer = maximum.Value,
        MaxAccountsPerCustomerOrigin = maximum.ToOrigin(), // who set it, who locked it
        HighestMaxAccountsPerCustomer =
            (int?)maximum.Limit?.Maximum ?? AccountLimitSettings.HighestMaxAccountsPerCustomer,
    };
}
```
<!-- /snippet -->
- `GET` with the same permission as the change; the platform's endpoint has its own handler and `SkipTenantResolution()`.
- A secret: only whether it is set (`bool IsApiKeySet`), never the value or a part of it.

## 2. The feature exports the section
```ts
// samples/Ticketing/src/web/features/backoffice/src/settings/index.ts
export const orderSettingsSection: SettingsSection = {
  id: 'orders', // /settings/orders
  label: 'Orders',
  labelKey: 'settings.orders',
  namespace: 'backoffice',
  description: { label: 'Seats per order', labelKey: 'settings.orders.description' },
  permission: 'reservations.settings.manage-tenant', // the permission of the endpoints
  component: lazyPage(() => import('./OrderSettingsSection/OrderSettingsSection.js'), 'OrderSettingsSection'),
};
```

## 3. The app lists it
```ts
// samples/Ticketing/src/web/app/src/features.ts
tenantSettings([orderSettingsSection]),
platformSettings([platformOrderSettingsSection]),
```
Add the paths `/settings` and `/platform-settings` to the navigation labels of `Layout.tsx` and its `locales`.

## 4. The form
`SettingsForm` in a `Card` with `headingLevel={2}` (the page has the `h1`); schema and fields as in every form ([forms-and-errors.md](forms-and-errors.md)):
```tsx
// samples/Ticketing/src/web/features/backoffice/src/settings/OrderSettingsSection/OrderSettingsForm.tsx
<SettingsForm
  title={t('settings.orders')}
  schema={schema}
  values={{ maxSeatsPerOrder: settings.maxSeatsPerOrder }}
  origins={{ maxSeatsPerOrder: settings.maxSeatsPerOrderOrigin }}
  save={save} // useApiMutation(…, { invalidates }) of the settings query
  testId="order-settings"
>
  {(form) => (
    <SettingField of={form} as={NumberField} name="maxSeatsPerOrder" label={t('settings.orders.seats')} help={t('settings.orders.seatsHelp', { max: highest })} testId="order-settings-seats" />
  )}
</SettingsForm>
```
`SettingsForm` does: the failed save and the wrong fields, Save after a change, "Use the default", no buttons when every setting is locked, the saved values as the new original ones, the question before leaving with unsaved changes. The section adds only what is its own.
|Prop or helper|For|
|-|-|
|`origins`|Each setting with a default; "Use the default" sends `null` (`change.Reset`) for all of them and keeps the other values. None: `{}`|
|`level="Platform"`|A platform section: "Use the default" shows when the platform set a value (default: the tenant)|
|`toChange={(values) => …}`|A request that differs from the values, e.g. lines of text → a list (`McpClientsForm`)|
|`isReadOnly`|A user without the right to change: no buttons (the fields: `isReadOnly` too)|
|`<SettingField of as name label help>`|`FormField` + who set the value and why it is locked; a locked `Checkbox`, `Switch`, `Select` or `RadioGroup` is disabled, the others read-only|
|`<FormField …>`|A field without an origin (a limit, a lock)|
|`as={SecretSettingField} isSet={…}`|Write-only: says whether it is set, never shows it. Value `''` = keep, `null` = remove (`change.Reset`), text = replace|
|`useSettingField()`, `useSettingChoice()`|The same explanation for a special field: `setting(origin, help?)`|

- A tighter platform limit: ask the count of tenants first, then a dialog with the correction (Ticketing `PlatformOrderSettingsForm`, `CorrectTenantsDialog`).

## Built in
- The list shows only the sections the admin has the permission for; a direct link to another one gets "no access", an unknown one the not-found page. The API still checks.
- No section to open: no navigation entry.
- A phone shows the list first, then the section with a way back. Layout: [SectionLayout](components/SectionLayout.md).
- Test ids: `settings`, `settings-<id>`, `settings-back`, `settings-refused`; form: `<testId>-problem`, `-save`, `-default`; secret: `<testId>-remove`.
