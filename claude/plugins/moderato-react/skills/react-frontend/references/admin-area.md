# Admin area (#272, #434)

One place per level where an admin finds what they manage. It builds no screen: each part is a screen that exists.
|Level|Address|Who|
|-|-|-|
|Organisation (tenant)|`/admin`|Admin of the organisation|
|Platform|`/admin` without an organisation|Platform admin: the accounts that belong to no organisation; those of an organisation after opening it|
|Unit|`/admin` behind the unit (`/w/core/p/studio/admin`)|Admin of that unit; same screens, the users of that unit and the units below it (ADR-0061)|

The address behind a tenant or unit is the same, so one `adminArea` serves every level; what the admin sees follows their permissions there. The app decides which parts it lists and in what order.

## Parts
```ts
// samples/Ticketing/src/web/app/src/features.ts
tenantSettings([organisationSettingsSection, orderSettingsSection]),
adminArea([
  usersAdminPart,   // @moderato-dev/module-identity: /users
  rolesAdminPart,   // /roles
  applicationsAdminPart,   // @moderato-dev/module-authorization-server: /applications
  venueAdminPart,   // the app's own: the settings of the unit (Ticketing: the venue)
  {
    id: 'settings', label: 'Settings', labelKey: 'admin.settings.title', namespace: 'app',
    description: { label: 'Name and contact of the organisation.', labelKey: 'admin.settings.description' },
    to: '/settings', permission: 'tenants.profile.read',
  },
]),
```
|Part|From|Screen|
|-|-|-|
|Users, Roles|`usersAdminPart`, `rolesAdminPart` (identity)|`/users`, `/roles`|
|Mail texts|`mailTemplatesAdminPart` (mail templates)|`/mail-templates`|
|Notification texts|`notificationTemplatesAdminPart` (notification templates)|`/notification-templates`|
|Settings|own part, `to: '/settings'`|The settings place; the section of the organisation is `organisationSettingsSection` (tenants)|
|Applications|`applicationsAdminPart` ([authorization server](../../../../moderato-dotnet/skills/packages/references/Moderato.Modules.AuthorizationServer.Screens.md))|`/applications`|
|Settings of a unit|the app: a screen of its own unit type (name, archive), as a part: `venueAdminPart` of `samples/Ticketing` (`/venue`, the name of the venue; only behind a venue's address, `isAllowed` asks `GET /venues/access` for the venue of the address)|-|

- `isAllowed` (async): for a right the admin has on one unit only, which their permissions do not tell. `usersAdminPart` asks the server (`GET /users/access`, for the unit of the address), `rolesAdminPart` asks `GET /roles` (refused without the right on that unit), the unit settings part asks its own endpoint. The server filters every list by the units the admin may see (ADR-0061).
- `permission` = the permission of the screen itself. A part the admin may not open is not listed; a direct link is refused by the screen, as always: for a right on one unit the screen asks the same endpoint as `isAllowed` before it shows a form (`VenuePage` of `samples/Ticketing`).
- Without a permitted part the navigation entry is gone; the page says so.
- Add `'/admin'` to the navigation labels of `Layout.tsx` and its `locales` (`nav./admin`).
- Test ids: `admin`, `admin-<id>`, `admin-<id>-open`, `admin-empty`.
