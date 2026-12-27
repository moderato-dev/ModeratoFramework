# Moderato.Modules.Identity

Status: stores the app users of `oidc` and `persona` sign-ins and the in-app accounts of `local`. Not yet: `windows` and `local` accounts as logins of an app user (#165), one user across tenants, register/reset endpoints.

The identity module (ADR-0062): ASP.NET Core Identity on EF Core, in the module's own schema `identity`, is the app user store of [`Moderato.AspNetCore.Identity`](Moderato.AspNetCore.Identity.md). One record per app user (`IdentityModuleUser : IdentityUser<Guid>`, namespace `Moderato.Modules.Identity.Infrastructure`); its `Id` is the app user id, kept over restarts. No Identity roles: roles come from the role source, or are managed in the app with `ManageRoles` (ADR-0061); `ManageUsers` manages the users only. The tables come from [`.Migrations`](Moderato.Modules.Identity.Migrations.md). Terms: `docs/GLOSSARY.md`.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity" />` in the host; `Moderato.Modules.Identity.Migrations` in the Migrator.
2. After `builder.AddModeratoBff()`: `builder.AddIdentityModule(...)`, then `builder.AddModeratoIdentity()` (app users) or `builder.AddModeratoBffLocalSignIn<IdentityModuleUser>()` (local accounts); not both yet (#165).
3. Screens, with `ManageRoles` or `ManageUsers`: npm package `@moderato-dev/module-identity` ([below](#screen)).

## Use
```csharp
builder.AddModeratoBff();
builder.AddIdentityModule(identity => identity
    .UseSqlServerConnectionString("Identity", fallbackName: "Default")   // Identity + EF Core store, schema identity
    .UseUsersPerTenant());                                               // app with tenants: required, no default
builder.AddModeratoIdentity(i => i.WhenEmailIsKnown(BffDefaults.OpenIdConnectScheme, KnownEmailLinking.Refuse));   // required
builder.Services.Configure<IdentityOptions>(o => o.Password.RequiredLength = 12);   // Identity's options stay native
```

## User scope
|App|Choice|One person in two tenants|
|-|-|-|
|With tenants|`UseUsersPerTenant()`; without it the host does not start|Two app users, each with own profile, logins and roles; user names and logins are unique within a tenant. A sign-in without a tenant = a user of the platform, in no tenant|
|Without tenants|Nothing to choose (`UseUsersPerTenant()` stops the start)|One app user; no tenant column|

The tenant is a column (`TenantId`) next to the user, its logins and its roles, never part of an id. The Migrator gets the same choice: `AddIdentity(hasUsersPerTenant: true)`.

|Registered|What|
|-|-|
|`IAppUserStore`|App users, logins (`UserLoginInfo`; provider and key are case sensitive) and roles, in the tenant of the scope. An own store registered before wins|
|`AddIdentityCore<IdentityModuleUser>()` · sign-in manager · `AddDefaultTokenProviders()`|`UserManager`/`SignInManager`; tokens for password reset and e-mail confirmation (Data Protection). `IsEnabled = false`: no sign-in, also not with a password|
|`AddEntityFrameworkStores<…>()`|The module's DbContext, SQL Server, schema `identity`; `IdentityOptions.Stores.SchemaVersion` = version 1 (the frozen migration's layout)|
|`ISecurityEventRecorder`|Security events ([audit](../../dotnet-backend/references/audit.md)) as audit records of module `identity`, about entity type `user`, through the module's own outbox; those of a suspended tenant do not wait. The host needs `AddModeratoMessaging` and `identity` in the `AuditedModules(...)` of the audit module|

|Recorded for you|With|
|-|-|
|Sign-in (every BFF scheme)|User, tenant and session (the session keeps IP and device), scheme|
|Sign-out, of one tenant or everywhere|User, tenant, session, scheme|
|Refused sign-in (local account, app users, other or suspended tenant)|A known user by ID; else nobody: never the typed name. Scheme, reason, time, the requested tenant. No session: there is none yet|
|Tenant suspended or resumed (`Moderato.Modules.Tenants`)|Tenant, the user who did it|
|Role change of an app user: `IAppUserStore` (`SetRolesAsync`, `UpdateAsync`), sign-in, refresh or the endpoints of `ManageRoles`|Roles added and removed (on a unit: `role@unitId`), tenant, the user who did it (none at a sign-in or refresh); stored in the transaction of the change. Not role claims of local accounts (`AddClaimAsync`): record those yourself|

- An unknown login with the e-mail of a user: [`WhenEmailIsKnown`](Moderato.AspNetCore.Identity.md#a-new-login-with-the-address-of-a-user), a choice of the app. Other matches: `IAppUserResolver` with verified claims.
- With `UseUsersPerTenant()` the platform admin sees and blocks the users of a tenant ([tenant module](Moderato.Modules.Tenants.md)), also without `ManageRoles`. Without a tenant in the request, every endpoint of the module is about the accounts that belong to no tenant (platform and local accounts), with the same permissions: give the `RoleLevels.App` role `users.read`, or it has no Users screen.
- Local accounts need a [pepper](Moderato.Modules.Identity.Passwords.md), a secret, or the host does not start; there also: `RefuseBreachedPasswords`. Hooks (the app's endpoints, no framework UI yet): register = `UserManager.CreateAsync(user, password)`; password reset = `GeneratePasswordResetTokenAsync` → a link through an `IEmailSender<IdentityModuleUser>` → `ResetPasswordAsync`; roles = `AddClaimAsync(user, new(ClaimTypes.Role, "teller"))`, mapped to permissions by `Moderato:Bff:RolePermissions`. Answer register and reset the same way for known and unknown addresses (no account enumeration). The sign-in pages know no tenant of a local account: create local accounts outside a tenant.

### Sessions and sign-in history
Every sign-in of an app user or local account is a row (and sets `LastSignInAt`; an own `ISecurityEventRecorder` does not): time, last request (some minutes exact), scheme, device (user agent), IP address. The user sees and ends the own ones on the account page (`/account/sessions?isOpen=`, `isCurrent` = this device; `DELETE ?keepCurrent=true` = the other devices) or at `/bff/sessions` ([BFF](Moderato.AspNetCore.Bff.md)), an administrator those of a user (below). Ending sessions is an audit record about the user: who did it, how many.

|Change|Ends at the next request|
|-|-|
|User blocked (`IsEnabled = false`: endpoint, `IAppUserStore` or `UserManager`; not `ExecuteUpdate` or SQL)|Every session; also the connected applications: every `IUserAccessEnder` is called. Unblocking brings nothing back|
|Password (Identity's security stamp), roles of that user, role claims of a local account|Every session of the user, also the one that made the change. A password also ends the connected applications (`IUserAccessEnder.EndAfterPasswordChangeAsync`), [as the setting says](Moderato.Modules.AuthorizationServer.md#tokens)|
|A role itself (permissions, switched off, deleted, default for everyone); other groups at the provider while a session is open|No session; it counts from the next role refresh or recheck|
|Too many wrong passwords (lockout)|Nothing: else anybody could sign a user out|

- Something else that lets a user in (own keys): `services.AddScoped<IUserAccessEnder, …>()`. Sessions from before the upgrade to this version end at the role refresh only. History: `identity.KeepSignInHistoryFor(TimeSpan.FromDays(30))`, default 90 days; every 6 hours older sign-ins are deleted, and an open session of that age loses its device and address. The audit log keeps the sign-in without them.

### First admin (local accounts only)
The Migrator adds one: `.AddIdentity(hasUsersPerTenant: false).AddFirstAdmin("admin", hasUsersPerTenant: false)` (`true` with `UseUsersPerTenant()`). The role is a key of the host's `Moderato:Bff:RolePermissions` and may do everything the installation offers: with the [tenants module](Moderato.Modules.Tenants.md) the platform role (`tenants.*`), else the app's admin role. Map it in `appsettings.json`, not only for Development.
1. Secret configuration of the Migrator: `Moderato:Identity:FirstAdmin:Email` and `:Password` (12 characters or more; never logged).
2. Run it. Only while no account has the role, and never a change to an account that exists; every next run does nothing.
3. Sign in: the password works once, then the admin chooses an own one.
4. Remove the password from the configuration.

OpenID Connect or Windows: no `AddFirstAdmin`. The first platform admin gets the role from the provider: `ClaimsRoleSource` ([Moderato.AspNetCore.Identity](Moderato.AspNetCore.Identity.md)) or `ClaimMappings`. The first admin of a tenant: [multitenancy.md](../../dotnet-backend/references/multitenancy.md).

## Manage users only
`identity.ManageUsers()` instead of `ManageRoles` (which includes it), for an app whose roles are not managed here: `UseProviderManagedUsers` or an own role source (roles read-only, blocking works), or local accounts (roles = role claims, name and one-time password can be changed). The same user and session endpoints and the screens; no endpoint that gives or changes a role. Audit and permissions as below.

## Manage roles in the app
```csharp
builder.AddIdentityModule(identity => identity
    .UseSqlServerConnectionString("Identity", fallbackName: "Default")
    .UseUsersPerTenant()
    .ManageRoles(roles => roles
        .UseTenantAdminRole("admin")          // required with users per tenant: the static role every tenant keeps
        .AllowOwnRoles(RoleLevels.Tenant)));  // opt-in; leave out: static roles only, no create or copy endpoints
builder.AddModeratoIdentity(i => i
    .AddRole<AdminRole>()       // name "admin"; .. IdentityPermissions.All, .. SchoolPermissions.All
    .AddRole<TeacherRole>());   // Levels = RoleLevels.Tenant | RoleLevels.Unit
```
Which roles in code, which made by admins: [a role in code](Moderato.AspNetCore.Identity.md#a-role-in-code). Host: add `IdentityModule.ModuleName` to `AuditedModules(...)`. Not with roles from claims (one role source): the host does not start; nor with a static role without a level.

|Level|Who|
|-|-|
|`App`|Every user of an app without tenants; with tenants the platform users|
|`Tenant`|The users of one tenant. Every tenant has its own roles, switches and default roles|
|`Unit`|One unit and every unit below it; needs `services.AddUnitTree<TDbContext>()` ([units.md](../../dotnet-backend/references/units.md))|
|`ThisLevelOnly`|Next to a level: the role does not count for the units below (`RoleLevels.Unit \| RoleLevels.ThisLevelOnly`); for own roles in `AllowOwnRoles`|

A static role grants nothing outside its levels: a user without a tenant who holds a `Tenant` role (such as a default role) has no permission.

|Endpoint (`/api/moderato/identity`)|Permission `identity.…`|What|
|-|-|-|
|`GET /roles` · `/roles/{role}` · `/roles/permissions`|`roles.read`|Static and own roles with their number of users · one · the permissions a role can have, `isHeld` = the caller may give it|
|`POST /roles` · `POST /roles/{role}/copy`|`roles.create` · `roles.copy`|A new own role · from a static or own role; 409 `identity.role-name-taken`|
|`PUT /roles/{role}` with `If-Match` · `DELETE /roles/{role}`|`roles.edit` · `roles.delete`|Own roles only (422 `identity.role-read-only`); a deleted role is taken from its users|
|`POST /roles/{role}/disable` · `/enable`|`roles.disable` · `roles.enable`|Static roles: off = grants nothing, assignments stay|
|`GET /roles/{role}/default` · `POST` · `DELETE`|`roles.set-default`|Number of existing users that would get it · make default with that number as `confirmedUsers` (409 `identity.default-role-users-changed` when it changed) · no longer default, nobody loses it|
|`QUERY /users`|`users.read`, for the tenant or on a unit|The users of the own tenant: `search`, `isEnabled`, `role`, `lastSignIn` (`In7Days`, `In30Days`, `NotIn90Days`, `Never`), `sort` (`Name`, `LastSignIn`), `direction`|
|`POST /users/{userId}/disable` · `/enable` · `POST /users/disable` · `/users/enable`|`users.disable` · `.enable`, for the tenant or on a unit|One user; a disabled user is out at the next request; disabling again repeats a failed end of the connected applications · up to 100 `appUserIds`: each user on its own; 200 with `refused` (`code`, `detail`) for who stayed as they were|
|`GET /users/access`|signed in|What the caller may do with users on any level, and the roles to filter on: for a menu and buttons|
|`GET /users/{userId}` · `PUT` · `POST /users/{userId}/one-time-password`|`users.read` · `users.edit` · `users.set-one-time-password`|Profile and sign-in methods · display name, local accounts only (422 `identity.profile-read-only`) · a generated password, in this answer only (`no-store`), that works once; it replaces the old one, ends every session and a lockout; not for an external user (422 `identity.no-local-account`) or oneself (`identity.own-password`)|
|`GET /users/{userId}/permissions` · `GET /roles/{role}/units?search=`|`role-assignments.read` · `.assign`|Roles (default, switched off, external, `canRemove`), the roles the caller may give, and per permission every role and level it comes from; external roles: last sign-in and last sync · the first 20 units the caller may give the role on|
|`GET /users/{userId}/sessions` · `DELETE /users/{userId}/sessions` · `/sessions/{userSessionId}`|`sessions.read` · `sessions.end`|Sign-ins of a user, last first, paged; `?isOpen=true`: still signed in · sign the user out everywhere · end one session|
|`GET /users/{userId}/roles` · `PUT` · `DELETE /users/{userId}/roles/{role}?unitId=`|`role-assignments.read` · `.assign` · `.remove`|Without `unitId`: the whole tenant (or app); not when these come from outside (422 `identity.roles-external`). `PUT` and `DELETE` with `unitId`: the permission on that unit; one for the tenant with `ThisLevelOnly` does not count|
|`GET /units/{unitId}/members`|`role-assignments.read` on that unit; one for the tenant with `ThisLevelOnly` does not count|Paged: users with a role on the unit, or on a higher unit that counts here; `unitId` per role says where it is given. Only with `AddUnitTree`|

- A tenant keeps at least one enabled tenant admin: taking the role from the last one, disabling or deleting them is refused (422 `identity.last-tenant-admin`; with `UserManager` a `LastTenantAdminException`), also when two admins do it at the same moment. With `EnableRetryOnFailure` such a change is not saved again after a lost connection: the request fails and the user repeats it. The role itself cannot be switched off in a tenant.
- First tenant admin (`ITenantAdmins` in `.Contracts`, in a scope of that tenant): `AddAsync(appUserId)` for a user that exists, or `NameFirstAsync(email)`: the first sign-in with that address and `email_verified = true` (or Entra ID's optional claim `xms_edov`) gets the role, whatever the sign-in policy says. Naming again replaces the name; once the tenant has an enabled admin it does nothing. Entra ID: add the optional claims `email` and `xms_edov` to the ID token; without them nobody matches.
- Users per level: a permission `users.…` for the tenant is about all its users. Behind the address of a unit (`/s/south/users`) only the users with a role on that unit or below it are there, for every caller; roles themselves are changed with a permission for the tenant only. On a unit it is about the users with a role there or below it: others are not in the list (404 `identity.user-not-found`), and a user who also has a role on another unit cannot be disabled or enabled (422 `identity.user-on-other-units`).
- [Invitations](Moderato.Modules.Identity.AccountMail.md#invitations) by mail, with roles (`users.invite`): only with `AddInvitations(…)`. Nobody disables their own account (422 `identity.own-account`). Nobody disables or enables a user with permissions they do not have. Nobody gives what they do not have: a permission added to a role, a role assigned, removed, made default or switched on needs all of those permissions with the caller (422 `identity.permissions-not-held`). On a unit: held there, and for a role that counts below also below. So nobody gives a role on a unit where they may not manage members.
- At most 500 roles per user and level, `LimitRolesPerUser(n)` up to 1,000 (422 `identity.too-many-roles`: give one role on a higher level). A change works from the next request: `RoleRefresh` becomes `EveryRequest` unless the configuration sets it. Role → permissions: at most one query per tenant per second and instance.
- `IAccessResolver` (`.Contracts`): the current user's permissions for the tenant and per unit, loaded once per request. Endpoint policies see the tenant (or app) level only; for a unit ask `IUnitAccess` or `access.Has(permission, unitId)` in the handler, for a menu `HasOnAnyLevel`.
- Audit: entities `role`, `role-assignment`, `user` and `named-tenant-admin` (names, addresses and hashes left out), scopes `audit.identity.role-…` and `.user-…`; each role change of a user is a security event too.

## Screen
`@moderato-dev/module-identity` (en, nl, fr, de), needs `ManageRoles` or `ManageUsers`; example `samples/Ticketing/src/web/app/src/features.ts`.

- `identityFeature` in `features`, `identityMessages` in `featureMessages`: `/users`, menu entry included: search, filters, sort and page in the URL; block and unblock one or several users. `/users/<id>?tab=roles`: `profile` (default), `sign-in-methods`, `roles`, `sessions`, `history`; a tab without the right is not there. `/roles` (menu entry for `identity.roles.read`): fixed roles are read-only and can be copied; with own roles (`ManageRoles`): new role at `/roles/new`, `/roles/<role>` with the permissions as a tree by module and category (an item or a whole group; what the admin does not hold is disabled), make default (asks first, with the number of existing users who get it), switch off, delete. A tenant admin sees the own tenant, an admin of a unit the users of that unit. A platform admin sees the accounts of no tenant, and opens a tenant for its users ([tenant module](Moderato.Modules.Tenants.md#screens)); no list over all tenants. `usersAdminPart` and `rolesAdminPart` are the parts of [`adminArea`](../../../../moderato-react/skills/react-frontend/references/admin-area.md). `signInRequirementsSettingsSection`: which roles need a second step ([sign-in requirements](Moderato.AspNetCore.Bff.SignInRequirements.md#tenants-ask-more)).
- `LastSignInAt` is kept with the security event of a sign-in (`ISecurityEventRecorder`): an own recorder does not fill it. Logins on `/my-account` and the `sign-in-methods` tab: add, remove and merge with `AddLoginLinks`. Account page: `AddAccountPage(a => a.AllowAvatars().AddProfileField("jobTitle", "Job title", maxLength: 40, isRequired: true))`, `accountFeature` at `/my-account` (`/account` is the sign-in bundle), or `accountPage([connectedApplicationsSection, …])` with cards of other modules ([connected applications, personal keys](Moderato.Modules.AuthorizationServer.Screens.md)); API `/api/moderato/identity/account`, no permission, always the session user, also one without a tenant. Profile (name, email with verified flag, language, time zone, own fields) saved with `If-Match` (`version`), seen at once in `/bff/user` and `IUserProfiles`; what the provider sends (name, email) is read-only and follows it (`KeepProviderProfileAsync`). Password (local): ends every session. Avatar: files module `UsedBy("identity")`; `GET /account/avatar/thumbnail` is the 96 px copy (404 until made: placeholder). Own sign-ins: `/account/sessions` (list, end one, end all). Opt-in security features are own packages added with `AddFeature(...)`: [AccountMail](Moderato.Modules.Identity.AccountMail.md) (`AddAccountMails()`), [TwoFactor](Moderato.Modules.Identity.TwoFactor.md) (`AddTwoFactor(…)`; an administrator resets it with `users.reset-two-factor`), [Passkeys](Moderato.Modules.Identity.Passkeys.md) (`AddPasskeys(…)`).

## Events
Published through the module's outbox, in the transaction of the change, also for a change with `UserManager`; a change that fails or rolls back publishes nothing. The host needs messaging (`AddModeratoMessaging`), else it does not start. Contracts: [`.Contracts`](Moderato.Modules.Identity.Contracts.md).

|Event|When|
|-|-|
|`AppUserCreated`|A new app user (first sign-in, or `CreateAsync`); it has the default roles|
|`LoginAdded` · `LoginRemoved`|A login is added, the first one included · removed (`UserManager.RemoveLoginAsync`)|
|`AppUserRolesChanged`|The roles differ after a sign-in, refresh or change; the first roles of a new user too. Same roles: nothing. Not for a role on a unit|
|`AppUsersMerged`|Two users became one ([`AddLoginLinks`](Moderato.Modules.Identity.AccountMail.md#more-logins-per-user)); `LoginAdded` and `LoginRemoved` are not published for the logins that move|

The tenant is the message's `tenant-id` header, not in the body. Partition key: the app user id, so one user's events stay in order.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`UseSqlServer(connectionString)` · `UseSqlServerConnectionString(name, sqlServer?, fallbackName?)`|required|The module's database (convention: connection string `Identity`, else `Default` = the app's database, one schema per module); the name is read when the first DbContext is built|
|`KeepSignInHistoryFor(time)`|90 days|How long device and IP address of a sign-in are kept|
|`ManageUsers()` · `ManageRoles(roles => …)`|off|Users managed in the app · Roles managed in the app; `UseTenantAdminRole(role)`, `AllowOwnRoles(levels)`, `LimitRolesPerUser(n)`|
|`IdentityOptions`|ASP.NET Core's|Password rules, lockout (5 failures → 5 min), `RequireConfirmedAccount`, user name characters (the module allows any, so every email address can be a user name; a narrower list refuses a new address outside it)|

## Rules
- [Security](../../../../moderato-engineering/skills/security/SKILL.md) · ADR-0062 · ADR-0036 · ADR-0005 (module migrations)
- Other modules key on the app user id and follow the events, never these tables. Roles in the `AppUserRoles` table change only through `IAppUserStore` or the endpoints of `ManageRoles` (the event lists all roles of the user).
- Login keys: provider 128, key 256 characters (`IdentityModuleTables`): fits a SQL Server index key and an OpenID Connect `sub`. Other text columns: `StringLengths.Default`; password hash, stamps, phone number, claims, tokens and the provider display name are explicitly `nvarchar(max)`, as ASP.NET Core Identity maps them.
