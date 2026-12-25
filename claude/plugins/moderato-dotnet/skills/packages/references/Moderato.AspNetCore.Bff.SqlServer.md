# Moderato.AspNetCore.Bff.SqlServer

Keeps the BFF sessions of [`Moderato.AspNetCore.Bff`](Moderato.AspNetCore.Bff.md) in SQL Server (ADR-0047): Microsoft's SQL Server cache, registered as the keyed `IDistributedCache` (`BffDefaults.SessionStoreKey`) on table `bff.Sessions`. A second table, `bff.UserSessions`, tracks the sessions of users the app does not store (Windows accounts), so they can be listed and ended (`IUserSessions`). Both tables come from `BffSessionStoreMigrations` in [`Moderato.Migrations`](Moderato.Migrations.md).

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Bff.SqlServer" />` in the host.
2. `builder.AddModeratoBffSqlServerSessionStore("Default")` next to `AddModeratoBff()`: the name of the connection string under `ConnectionStrings`.
3. The Migrator: `.AddBffSessions()` (`Moderato.Migrations`; `BffSessionStoreMigrations.MigrateUp`, schema `bff`, history `bff.VersionInfo`).

## Use
```csharp
builder.AddModeratoBff();
builder.AddModeratoBffSqlServerSessionStore("Default");
```

|Type|Meaning|
|-|-|
|`AddModeratoBffSqlServerSessionStore(name)`|Registers the SQL Server cache as the keyed session cache; a missing connection string fails when the store is first resolved, naming it|
|`BffSqlServerExtensions.Schema` · `Table`|`bff` · `Sessions`|

## Rules
- Each request reads one row by key, and sliding expiration updates `ExpiresAtTime` on every read; expired rows are removed by the cache itself.
- `bff.UserSessions`: user ID, scheme, device, IP address, times; 90 days after the sign-in a later sign-in deletes the row.
- Another store (Redis, own): register your `IDistributedCache` with `AddKeyedSingleton<IDistributedCache>(BffDefaults.SessionStoreKey, ...)` instead; never the app's unkeyed cache.
