# Moderato.Modules.Tenants.Migrations

The migrations of the tenant module ([Moderato.Modules.Tenants](Moderato.Modules.Tenants.md)), for the app's Migrator: schema `tenants`, its tenants, their slugs and the module's outbox, history `tenants.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.Tenants.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddTenants()` in the Migrator's `DatabaseMigrations.Configure`, after the app's modules.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddTenants();   // ConnectionStrings:Tenants, else Default
```

|Type|Meaning|
|-|-|
|`migrator.AddTenants(connectionStringName = "Tenants")`|The tenant migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`TenantsMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending migrations · `tenants`|
|`M_20261224_0001_CreateTenants`|Version 1 (`2026_12_24_0001`); public only because FluentMigrator finds exported migrations|

## Rules
- The schema matches the module's DbContext (tested with `SchemaAssert` in the module's tests); a changed layout ships as a new migration in this package.
