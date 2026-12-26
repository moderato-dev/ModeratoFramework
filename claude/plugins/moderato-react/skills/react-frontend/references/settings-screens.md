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
An ordinary edit form ([forms-and-errors.md](forms-and-errors.md)) in a `Card` with `headingLevel={2}` (the page has the `h1`):
```tsx
// samples/Ticketing/src/web/features/backoffice/src/settings/OrderSettingsSection/OrderSettingsForm.tsx
const setting = useSettingField();
<NumberField {...bindField<number | null>(field)} {...setting(settings.maxSeatsPerOrderOrigin, t('settings.orders.seatsHelp', { max }))} label={…} />
```
|Helper|Gives the field|
|-|-|
|`useSettingField()` → `setting(origin, help?)`|`description`: help, who set the value, why it is locked; `isReadOnly` when locked|
|`useSettingChoice()` → `setting(origin, help?)`|The same with `isDisabled`, for `Checkbox`, `Switch`, `Select`, `RadioGroup` (HTML has no read-only one)|
|`<SecretSettingField isSet={…} {...bindField<string \| null>(field)} />`|Write-only: says whether it is set, never shows it. Value `''` = keep, `null` = remove (`change.Reset`), text = replace|

- Locked: the value stays visible with the reason; no save button.
- "Use the default" sends `null` (`change.Reset`); show it only when `setIn` is this layer.
- After a save: `invalidates` the settings query, then `form.reset()` in `onSuccess`: value and origin are the new ones.
- A tighter platform limit: ask the count of tenants first, then a dialog with the correction (Ticketing `CorrectTenantsDialog`).

## Built in
- The list shows only the sections the admin has the permission for; a direct link to another one gets "no access", an unknown one the not-found page. The API still checks.
- No section to open: no navigation entry.
- A phone shows the list first, then the section with a way back. Layout: [SectionLayout](components/SectionLayout.md).
- Test ids: `settings`, `settings-<id>`, `settings-back`, `settings-refused`; secret: `<testId>-remove`.
