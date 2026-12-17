# Moderato.AspNetCore.Bff.SqlServer

Keeps the BFF sessions of [`Moderato.AspNetCore.Bff`](Moderato.AspNetCore.Bff.md) in SQL Server (ADR-0047): Microsoft's SQL Server cache, registered as the keyed `IDistributedCache` (`BffDefaults.SessionStoreKey`) on table `bff.Sessions`. The table comes from [`Moderato.AspNetCore.Bff.SqlServer.Migrations`](Moderato.AspNetCore.Bff.SqlServer.Migrations.md).

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Bff.SqlServer" />` in the host.
2. `builder.AddModeratoBffSqlServerSessionStore("Default")` next to `AddModeratoBff()`: the name of the connection string under `ConnectionStrings`.
3. The Migrator runs `BffSessionStoreMigrations.MigrateUp` (the migrations package).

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
- Each request reads one row by key; expired rows are removed by the cache itself.
- Another store (Redis, own): register your `IDistributedCache` with `AddKeyedSingleton<IDistributedCache>(BffDefaults.SessionStoreKey, ...)` instead; never the app's unkeyed cache.
