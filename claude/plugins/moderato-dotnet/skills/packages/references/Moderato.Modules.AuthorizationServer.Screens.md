# Screens and messages (Moderato.Modules.AuthorizationServer)

Who works as which user, and ending that: for admins, and for users on their account page. Example: `samples/Ticketing` (`features.ts`, `AppRoles.cs`).

## Web
`@moderato-dev/module-authorization-server` (en, nl, fr, de); `applicationsMessages` in `featureMessages`.
|Export|Where|Shows|Permission (`AuthorizationServerPermissions`)|
|-|-|-|-|
|`applicationsFeature`|`features`: `/applications`|Applications, connections and personal keys of the tenant; end one, or all of a user or an application|`ConnectionsRead`, `ConnectionsEnd`|
|`platformApplicationsFeature`|`features`: `/platform-applications`|The same of every tenant. An app without tenants uses only this one|`ConnectionsReadPlatform`, `ConnectionsEndPlatform`|
|`applicationsAdminPart`|[`adminArea([...])`](../../../../moderato-react/skills/react-frontend/references/admin-area.md)|Link to `/applications`|`ConnectionsRead`|
|`mcpClientsSettingsSection`|[`tenantSettings([...])`](../../../../moderato-react/skills/react-frontend/references/settings-screens.md)|Which AI products may connect: policy and lists|`SettingsManageTenant`|
|`platformMcpClientsSettingsSection`|`platformSettings([...])`|The same for the platform|`SettingsManagePlatform`|
|`connectedApplicationsSection`, `personalKeysSection`|`accountPage([...])` ([identity module](Moderato.Modules.Identity.md#screen))|The user's own; ending is always allowed|none, signed in|

- Roles: `.. AuthorizationServerPermissions.Tenant` for the tenant admin, `.. AuthorizationServerPermissions.Platform` for the platform role.
- Saving the policy needs the settings module; without it: 409 `settings.not-changeable`. Then leave the settings sections and permissions out.
- `personalKeysSection` only with `AllowPersonalKeys`. The user makes a key on the screen (name, permission groups, days, units; the secret shows once) and duplicates one (new secret and expiry). The unit choice needs the app's unit tree at `/account`, which has no tenant: in a multi-tenant app with tenant-isolated units the list is empty, so a key is limited to units through `IPersonalKeys`.
- Ending works at once: access and refresh token, and the remembered consent.

## Module
`AddAuthorizationServerModule` puts the module `authorizationServer` in the module registry, also with `None`: it has an outbox (`oauth.OutboxMessages`: run the Migrator) and an audit event to subscribe to. With `AuditedModules(<all modules>)` and Service Bus: regenerate `compose/servicebus-emulator.json`.

## API (`/api/moderato/authorization-server`, session only)
|Endpoint|What|
|-|-|
|`GET /applications`|The applications, with what they are and whether they are verified|
|`GET /connections?clientId=` · `DELETE /connections/{id}` · `POST /connections/end` `{ clientId, userId? }`|List · end one · end all of an application, or of one user with it|
|`GET /personal-keys` · `DELETE /personal-keys/{id}`|List, never the secret · revoke|
|`GET /account/personal-keys/options` · `POST /account/personal-keys` `{ name, expiresAt, permissionGroups, unitIds? }` · `POST /account/personal-keys/{id}/duplicate` `{ expiresAt }`|Own only: what the form offers · make · copy; the answer has the secret, once|
|`GET` · `PUT /settings/mcp-clients`|The policy, with where each value was set|

The same behind `/platform` for a platform user, and `/account/connections` · `/account/personal-keys` for the user's own.

## Message about a new connection
`UseNewConnectionNotice` is required: `None`, or `Notification`: the user gets a message (inbox and mail) when an application gets access. Not when it connects again while an earlier connection still works.
1. The app has [notifications](Moderato.Notifications.Messaging.md) and [messaging](Moderato.Messaging.md).
2. The module that dispatches subscribes: `SubscribesAs<NotificationQueuedIntegrationEvent, DispatchQueuedNotification>(NotificationQueuedIntegrationEvent.MessageTypeOf("authorizationServer"))`.

The message is stored in the transaction of the connection. The type `authorization-server.application-connected` is required: a user cannot switch it off.
