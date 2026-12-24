# Moderato.Modules.Identity.Migrations

The migrations of the identity module ([Moderato.Modules.Identity](Moderato.Modules.Identity.md)), for the app's Migrator: schema `identity`, ASP.NET Core Identity's user tables (schema version 1, no roles), history `identity.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.Identity.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddIdentity()` in the Migrator's `DatabaseMigrations.Configure`, after the app's modules.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddAudit().AddIdentity();   // ConnectionStrings:Identity, else Default
```

|Type|Meaning|
|-|-|
|`migrator.AddIdentity(connectionStringName = "Identity")`|The identity migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`IdentityMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending identity migrations · `identity`|
|`CreateIdentityAccounts`|Version 1 (`2026_12_17_0001`): `AspNetUsers`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`; public only because FluentMigrator finds exported migrations|
|`AddIdentityOutbox`|`2026_12_24_0001`: `OutboxMessages`, `InboxMessages` for the security events|

## Rules
- ADR-0005 (module migrations) · ADR-0036
