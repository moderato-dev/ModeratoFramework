# Moderato.Modules.Identity

Status: stores the app users of `oidc` and `persona` sign-ins and the in-app accounts of `local`. Not yet: `windows` and `local` accounts as logins of an app user (#165), one user across tenants, passkeys (Identity schema version 3), register/reset endpoints.

The identity module (ADR-0062): ASP.NET Core Identity on EF Core, in the module's own schema `identity`, is the app user store of [`Moderato.AspNetCore.Identity`](Moderato.AspNetCore.Identity.md). One record per app user (`IdentityModuleUser : IdentityUser<Guid>`); its `Id` is the app user id, kept over restarts. No Identity roles: roles come from the role source. The tables come from [`.Migrations`](Moderato.Modules.Identity.Migrations.md). Terms: `docs/GLOSSARY.md`.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity" />` in the host; `Moderato.Modules.Identity.Migrations` in the Migrator.
2. After `builder.AddModeratoBff()`: `builder.AddIdentityModule(...)`, then `builder.AddModeratoIdentity()` (app users) or `builder.AddModeratoBffLocalSignIn<IdentityModuleUser>()` (local accounts); not both yet (#165).

## Use
```csharp
builder.AddModeratoBff();
builder.AddIdentityModule(identity => identity
    .UseSqlServerConnectionString("Identity", fallbackName: "Default")   // Identity + EF Core store, schema identity
    .UseUsersPerTenant());                                               // app with tenants: required, no default
builder.AddModeratoIdentity();                                           // uses the module as its app user store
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
|`ISecurityEventRecorder`|Security events ([audit](../../dotnet-backend/references/audit.md)) as audit records of module `identity`, about entity type `user`, through the module's own outbox. The host needs `AddModeratoMessaging` and `identity` in the `AuditedModules(...)` of the audit module|

|Recorded for you|With|
|-|-|
|Sign-in (every BFF scheme)|User, tenant and session (the session keeps IP and device), scheme|
|Refused sign-in (local form, app users)|A known user by ID; else nobody: never the typed name. Scheme, reason, time. No session: there is none yet|
|Role change of an app user: `IAppUserStore` (`SetRolesAsync`, `UpdateAsync`), sign-in or refresh|Roles added and removed, tenant, the user who did it (none at a sign-in or refresh); stored in the transaction of the change. Not role claims of local accounts (`AddClaimAsync`): record those yourself|

An e-mail never links a login: an unknown login with a known e-mail is a new app user. Linking = `IAppUserResolver` with verified claims.

Local accounts, hooks (the app's endpoints, no framework UI yet): register = `UserManager.CreateAsync(user, password)`; password reset = `GeneratePasswordResetTokenAsync` → a link through an `IEmailSender<IdentityModuleUser>` → `ResetPasswordAsync`; roles = `AddClaimAsync(user, new(ClaimTypes.Role, "teller"))`, mapped to permissions by `Moderato:Bff:RolePermissions`. Answer register and reset the same way for known and unknown addresses (no account enumeration). The sign-in form knows no tenant: create local accounts outside a tenant.

## Events
Published through the module's outbox, in the transaction of the change, also for a change with `UserManager`; a change that fails or rolls back publishes nothing. The host needs messaging (`AddModeratoMessaging`), else it does not start. Contracts: [`.Contracts`](Moderato.Modules.Identity.Contracts.md).

|Event|When|
|-|-|
|`AppUserCreated`|A new app user (first sign-in, or `CreateAsync`)|
|`LoginAdded` · `LoginRemoved`|A login is added, the first one included · removed (`UserManager.RemoveLoginAsync`)|
|`AppUserRolesChanged`|The roles differ after a sign-in, refresh or change; the first roles of a new user too. Same roles: nothing|
|`AppUsersMerged`|Contract only; merging is #231|

The tenant is the message's `tenant-id` header, not in the body. Partition key: the app user id, so one user's events stay in order.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`UseSqlServer(connectionString)` · `UseSqlServerConnectionString(name, sqlServer?, fallbackName?)`|required|The module's database (convention: connection string `Identity`, else `Default` = the app's database, one schema per module); the name is read when the first DbContext is built|
|`UseUsersPerTenant()`|none: an app with tenants must choose|The user scope|
|`IdentityOptions`|ASP.NET Core's|Password rules, lockout (5 failures → 5 min), `RequireConfirmedAccount`, user name characters|

## Rules
- [Security](../../../../moderato-engineering/skills/security/SKILL.md) · ADR-0062 · ADR-0036 · ADR-0005 (module migrations)
- Other modules key on the app user id and follow the events, never these tables. Roles in the `AppUserRoles` table change only through `IAppUserStore` (the event lists all roles of the user).
- Login keys: provider 128, key 256 characters (`IdentityModuleTables`): fits a SQL Server index key and an OpenID Connect `sub`. Other text columns: `StringLengths.Default`; password hash, stamps, phone number, claims, tokens and the provider display name are explicitly `nvarchar(max)`, as ASP.NET Core Identity maps them.
