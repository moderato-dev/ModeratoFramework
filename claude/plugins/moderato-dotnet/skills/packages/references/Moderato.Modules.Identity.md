# Moderato.Modules.Identity

Status: first slice of the identity module (#161): in-app accounts for the `local` sign-in scheme. Not yet: app users and logins (#123), the windows login in this store (#165), passkeys (Identity schema version 3), register/reset endpoints.

The identity module (ADR-0036): ASP.NET Core Identity accounts (`IdentityUser`) on its EF Core store (`IdentityUserContext`: accounts, claims, logins, tokens; no Identity roles, roles come from the role source) in the module's own schema `identity`. The BFF signs in with them ([`Moderato.AspNetCore.Bff`](Moderato.AspNetCore.Bff.md): `AddModeratoBffLocalSignIn<IdentityUser>()`); the tables come from [`.Migrations`](Moderato.Modules.Identity.Migrations.md). Terms: `docs/GLOSSARY.md`.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity" />` in the host; `Moderato.Modules.Identity.Migrations` in the Migrator.
2. After `builder.AddModeratoBff()`: `builder.AddIdentityModule(i => i.UseSqlServerConnectionString("Identity", fallbackName: "Default"))`, then `builder.AddModeratoBffLocalSignIn<IdentityUser>()`.

## Use
```csharp
builder.AddModeratoBff();
builder.AddIdentityModule(identity => identity.UseSqlServerConnectionString("Identity", fallbackName: "Default"));   // Identity + EF Core store, schema identity
builder.AddModeratoBffLocalSignIn<IdentityUser>();                                            // /bff/login?scheme=local
builder.Services.Configure<IdentityOptions>(o => o.Password.RequiredLength = 12);              // Identity's options stay native
```

|Registered|What|
|-|-|
|`AddIdentityCore<IdentityUser>()` · `AddSignInManager()` · `AddDefaultTokenProviders()`|`UserManager`/`SignInManager`; tokens for password reset and e-mail confirmation (Data Protection)|
|`AddEntityFrameworkStores<IdentityModuleDbContext>()`|The module's DbContext, SQL Server, schema `identity`; `IdentityOptions.Stores.SchemaVersion` = version 1 (the frozen migration's layout)|

|`ISecurityEventRecorder`|Security events ([audit](../../dotnet-backend/references/audit.md)) as audit records of module `identity`, about entity type `user`, through the module's own outbox. The host needs `AddModeratoMessaging` and `identity` in the `AuditedModules(...)` of the audit module|

|Recorded for you|With|
|-|-|
|Sign-in (every BFF scheme)|User, tenant and session (the session keeps IP and device), scheme|
|Refused sign-in (local form, app users)|A known user by ID; else nobody: never the typed name. Scheme, reason, time. No session: there is none yet|
|Role change of an app user ([`Moderato.AspNetCore.Identity`](Moderato.AspNetCore.Identity.md))|Roles added and removed|

Hooks (the app's endpoints, no framework UI yet): register = `UserManager.CreateAsync(user, password)`; password reset = `GeneratePasswordResetTokenAsync` → a link through an `IEmailSender<IdentityUser>` → `ResetPasswordAsync`; roles = `AddClaimAsync(user, new(ClaimTypes.Role, "teller"))`, mapped to permissions by `Moderato:Bff:RolePermissions`. Answer register and reset the same way for known and unknown addresses (no account enumeration).

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`UseSqlServer(connectionString)` · `UseSqlServerConnectionString(name, sqlServer?, fallbackName?)`|required|The module's database (convention: connection string `Identity`, else `Default` = the app's database, one schema per module); the name is read when the first DbContext is built|
|`IdentityOptions`|ASP.NET Core's|Password rules, lockout (5 failures → 5 min), `RequireConfirmedAccount`, user name characters|

## Rules
- [Security](../../../../moderato-engineering/skills/security/SKILL.md) · ADR-0036 · ADR-0005 (module migrations)
- Login keys: provider 128, key 256 characters (`IdentityModuleTables`): fits a SQL Server index key and an OpenID Connect `sub`. Other text columns: `StringLengths.Default`; password hash, stamps, phone number, claims, tokens and the provider display name are explicitly `nvarchar(max)`, as ASP.NET Core Identity maps them.
