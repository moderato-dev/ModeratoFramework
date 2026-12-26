# Moderato.Modules.Identity.Migrations

The migrations of the identity module ([Moderato.Modules.Identity](Moderato.Modules.Identity.md)), for the app's Migrator: schema `identity`, ASP.NET Core Identity's user tables (schema version 1, no Identity roles) and the app users' roles, history `identity.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddIdentity(hasUsersPerTenant: true)` in the Migrator's `DatabaseMigrations.Configure`, after the app's modules; `false` in an app without tenants: the same choice as the host's `UseUsersPerTenant()`.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddAudit().AddIdentity(hasUsersPerTenant: true);   // ConnectionStrings:Identity, else Default
```

|Type|Meaning|
|-|-|
|`migrator.AddIdentity(hasUsersPerTenant, connectionStringName = "Identity")`|The identity migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`IdentityMigrations.MigrateUp(connectionString, hasUsersPerTenant, loggerFactory?)` · `Schema`|Applies the pending identity migrations · `identity`|
|`CreateIdentityAccounts`|Version 1 (`2026_12_17_0001`): `AspNetUsers`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`; public only because FluentMigrator finds exported migrations|
|`StoreEveryAppUser`|Version 2 (`2026_12_24_0001`): ids become GUIDs (preview accounts keep theirs; an id that is not a GUID stops the run and changes nothing), display name, enabled state, case-sensitive login keys, `AppUserRoles`|
|`AddUsersPerTenant`|Only with `hasUsersPerTenant: true` (`2026_12_24_0002`): `TenantId` on users, logins and roles, unique per tenant. Existing users stay outside every tenant. An app that gets tenants later runs it then|
|`AddAppUserEvents`|Version 3 (`2026_12_24_0003`): outbox and inbox tables for the app user events and the security events|
|`AddManagedRoles`|Version 4 (`2026_12_24_0004`): `Roles` (own roles, and what is set on static ones), `UnitId` on `AppUserRoles`|
|`AddManagedRolesPerTenant`|Only with `hasUsersPerTenant: true` (`2026_12_24_0005`): `TenantId` on `Roles`, unique per tenant|
|`AddNamedTenantAdmins`|Only with `hasUsersPerTenant: true` (`2026_12_24_0006`): `NamedTenantAdmins`, at most one e-mail address per tenant|
|`AddUserSessions`|Version 5 (`2026_12_25_0001`): `UserSessions` (sessions and sign-in history), `SessionStamp` on `AspNetUsers`|
|`AddUserSessionsPerTenant`|Only with `hasUsersPerTenant: true` (`2026_12_25_0002`): `TenantId` on `UserSessions`|
|`AddRolesSyncedAt`|Version 6 (`2026_12_25_0009`): `RolesSyncedAt` on `AspNetUsers`|
|`AddMergedUsers`|Version 7 (`2026_12_26_0101`): `MergedIntoId` on `AspNetUsers`|

## First admin
`migrator.AddFirstAdmin(role, hasUsersPerTenant)` ([how](Moderato.Modules.Identity.md#first-admin-local-accounts-only)) stores the password as the host does: give the Migrator the same `Moderato:Identity:Passwords` settings, [pepper](Moderato.Modules.Identity.Passwords.md) included. Without it the run stops.

## Rules
- ADR-0005 (module migrations) · ADR-0036 · ADR-0062
