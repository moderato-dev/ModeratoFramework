# Moderato.AspNetCore.Bff.SqlServer.Migrations

The migration of the BFF session table ([Moderato.AspNetCore.Bff.SqlServer](Moderato.AspNetCore.Bff.SqlServer.md)), for the app's Migrator: schema `bff`, table `Sessions` (the layout of `dotnet sql-cache create`), history `bff.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Bff.SqlServer.Migrations" />` in `<App>.Migrator` (never in the host: FluentMigrator stays out of it, ADR-0005).
2. `BffSessionStoreMigrations.MigrateUp(connectionString)` in the Migrator's `DatabaseMigrations.RunAsync`, on the database the host's session store connection string points to.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
BffSessionStoreMigrations.MigrateUp(ConnectionString(configuration, DefaultConnectionStringName), loggerFactory);
```

|Type|Meaning|
|-|-|
|`BffSessionStoreMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending migrations · `bff`|
|`CreateSessions`|Version 1 (`2026_12_17_0001`); public only because FluentMigrator finds exported migrations|

## Rules
- The table is Microsoft's SQL Server cache layout; a changed layout ships as a new migration.
