# Moderato.EntityFrameworkCore

Registers a module's DbContext on SQL Server, on the connection string of the module, and cleans the framework tables in its schema.

## Install
1. `<PackageReference Include="Moderato.EntityFrameworkCore" />` (or via `Moderato.Layer.Infrastructure.EfCore`)
2. In the module's `Add<Module>Database`: `services.AddModuleDbContext<TDbContext>(configuration, <M>Names.Module, options => …)`

## Use
<!-- snippet: add-banking-database -->
```csharp
// Banking.Infrastructure.Database/BankingDatabaseServiceCollectionExtensions.cs
public static IServiceCollection AddBankingDatabase(this IServiceCollection services, IConfiguration configuration)
{
    services.AddModuleDbContext<BankingDbContext>(
        configuration,
        BankingNames.Module,
        options => options.UseTenantIsolation().UseUnitIsolation());   // units: only in an app that has them
    services.AddScoped<ICustomerRepository, CustomerRepository>();
    services.AddScoped<IAccountRepository, AccountRepository>();
    // … the transfer repository and the read stores: the same shape
    services.AddEntityFrameworkIdempotency<BankingDbContext>(BankingNames.Module);
    return services;
}
```

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`ConnectionStrings:<module>`|—|The module's database; the name ignores case (`Banking`, `banking`)|
|`ConnectionStrings:Default`|—|Used when the module has none of its own; both missing: the first DbContext fails and names them|
|`Moderato:ModuleTables:InboxRetention`|30 days|How long a processed message stays known. Keep it longer than a message can come again (retries, dead-letter replay)|
|`Moderato:ModuleTables:CleanupInterval`|1 hour|Between two clean-ups, also before the first; at most 1 day|

## Rules
- The connection string is read when the first DbContext is built: the build-time OpenAPI run starts `Program` without one.
- `options` adds to `UseSqlServer`: `UseTenantIsolation()`, `UseUnitIsolation()`; never `EnableRetryOnFailure` (idempotency needs a user transaction).
- Clean-up comes with the outbox and the idempotency store: expired keys and old inbox rows go, in batches, on every instance of every host that has the module (safe at the same time; a failure is a warning, the next run tries again). No job in the module.
- A framework package with a table of its own in the module's schema: `services.AddModuleTableCleanup<TDbContext>((db, options, now, ct) => …)`. A module's own data: a recurring job.
- [data-access](../../dotnet-backend/references/data-access.md)
