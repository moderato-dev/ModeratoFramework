# Moderato.Modules.AuthorizationServer.Migrations

The migrations of the authorization server ([Moderato.Modules.AuthorizationServer](Moderato.Modules.AuthorizationServer.md)), for the app's Migrator: schema `oauth`, OpenIddict's applications, authorizations, scopes and tokens, history `oauth.VersionInfo`.

## Install
1. `<PackageReference Include="Moderato.Modules.AuthorizationServer.Migrations" />` in `<App>.Migrator` (never in the host).
2. `.AddAuthorizationServer()` in the Migrator's `DatabaseMigrations.Configure`, after the app's modules.

## Use
```csharp
// <App>.Migrator/DatabaseMigrations.cs
migrator.AddReferencedModules().AddAuthorizationServer();   // ConnectionStrings:AuthorizationServer, else Default
```

|Type|Meaning|
|-|-|
|`migrator.AddAuthorizationServer(connectionStringName = "AuthorizationServer")`|The migrations as a step of `ModeratoMigrator` ([Moderato.Migrations](Moderato.Migrations.md))|
|`AuthorizationServerMigrations.MigrateUp(connectionString)` · `Schema`|Applies the pending migrations · `oauth`|
|`M_20261224_0001_CreateAuthorizationServer`|Version 1 (`2026_12_24_0001`); public only because FluentMigrator finds exported migrations|

## Rules
- The schema matches the module's DbContext (tested with `SchemaAssert` in the module's tests); a new OpenIddict version with another layout ships as a new migration in this package.
