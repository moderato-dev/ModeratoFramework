# Moderato.EntityFrameworkCore

Registers a module's DbContext on SQL Server, on the connection string of the module.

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

## Rules
- The connection string is read when the first DbContext is built: the build-time OpenAPI run starts `Program` without one.
- `options` adds to `UseSqlServer`: `UseTenantIsolation()`, `UseUnitIsolation()`; never `EnableRetryOnFailure` (idempotency needs a user transaction).
- [data-access](../../dotnet-backend/references/data-access.md)
