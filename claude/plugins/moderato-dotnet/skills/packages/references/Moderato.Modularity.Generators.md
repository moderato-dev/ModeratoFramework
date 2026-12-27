# Moderato.Modularity.Generators

Incremental source generators, found at compile time (no runtime scanning: ADR-0019, ADR-0044); each emits nothing in a project that does not call it. No runtime dependency.
- `builder.AddReferencedModules()` in a host project adds every module the project references, as explicit `builder.AddModule<T>()` lines in the generated `AppModules.g.cs`.
- `migrator.AddReferencedModules()` in the app's Migrator adds every referenced module's migrations (ADR-0005), as explicit `migrator.Add("<name>", <M>Migrations.MigrateUp)` lines in the generated `ReferencedModuleMigrations.g.cs`.
- `migrator.AddHangfire(connectionStringName = "Jobs")`: Hangfire's schema, generated (`HangfireMigrations.g.cs`) when the Migrator references `Moderato.Jobs.Hangfire`; a package cannot offer it without pulling FluentMigrator into the host.

## Install
1. Via `Moderato.Layer.Host` in each host project (web host, worker host), or `<PackageReference Include="Moderato.Modularity.Generators" />` (the Migrator).
2. The host references the module projects (`<ProjectReference Include="../*/*.Module/*.Module.csproj" />`); its `Setup/<App>Modules.cs` (a worker: `AppModules.cs`) calls the method.
3. The Migrator references the modules' migrations (`<ProjectReference Include="../*/*.Database.Migrations/*.Database.Migrations.csproj" />`), each marked `[assembly: ModuleMigrationsAssembly(...)]` ([Moderato.Migrations](Moderato.Migrations.md)); its `DatabaseMigrations.Configure` calls the method before the audit module.

## Use
```csharp
// Shop.Host/Setup/ShopModules.cs — Program.cs calls builder.AddShopModules()
public static class ShopModules
{
    public static IHostApplicationBuilder AddShopModules(this IHostApplicationBuilder builder)
    {
        builder.AddReferencedModules();   // generated: AppModules.g.cs
        return builder;
    }
}
```
```csharp
// Generated (IDE: Dependencies > Analyzers > Moderato.Modularity.Generators > AppModules.g.cs)
public static IHostApplicationBuilder AddReferencedModules(this IHostApplicationBuilder builder)
{
    builder.AddModule<global::Catalog.Module.CatalogModule>();
    builder.AddModule<global::Orders.Module.OrdersModule>();
    return builder;
}
```

```csharp
// <App>.Migrator/DatabaseMigrations.cs
public static void Configure(MigratorBuilder migrator) => migrator.AddReferencedModules().AddAudit().AddHangfire();

// Generated (ReferencedModuleMigrations.g.cs, namespace Moderato.Migrations)
public static MigratorBuilder AddReferencedModules(this MigratorBuilder migrator)
{
    migrator.Add("Catalog", global::Catalog.Database.Migrations.CatalogMigrations.MigrateUp);
    migrator.Add("Orders", global::Orders.Database.Migrations.OrdersMigrations.MigrateUp);
    return migrator;
}
```

## Behaviour
|Case|Result|
|-|-|
|Module found|Public, non-abstract, non-generic class implementing `IModule` with a public parameterless constructor, in a referenced assembly (also transitively, e.g. through a package)|
|Order|By fully qualified type name|
|Framework module (`IFrameworkModule`, e.g. the audit module)|Left out: it takes options (`AddAuditModule(...)`)|
|Module declared in the host project itself|Left out (a host has no modules of its own)|
|Project does not call `AddReferencedModules()`|No generated file; calling it without the generator does not compile|
|Module added twice (generated and by hand)|`AddModule` throws at start|
|Migrations found|A referenced assembly with `[assembly: ModuleMigrationsAssembly(typeof(<M>Migrations), <name>)]`; an unmarked one (e.g. the audit module's, which the Migrator calls itself) is left out|
|Migrations order|By fully qualified `<M>Migrations` name; `ModeratoMigrator` checks cancellation before each step|
|`AddReferencedModules()` in a host vs a Migrator|The host's when the project references `Moderato.Modularity`, the Migrator's when it references `Moderato.Migrations`|

## Eject
A Migrator that runs a subset: copy the generated `migrator.Add(...)` lines into `DatabaseMigrations.cs` in place of the `AddReferencedModules()` call.
A host that runs a subset of the modules: copy the generated body into `Setup/<App>Modules.cs` (a worker: `AppModules.cs`) in place of the `AddReferencedModules()` call and delete the lines it does not run. `HostConventions.EverySubscriptionAndJobHasAHost` (`Moderato.Testing.Architecture`) checks that every subscription and job still has a host.

## Rules
- [Architecture: wiring](../../dotnet-backend/references/architecture.md)
- ADR-0019 (compile-time generation), ADR-0044 (hosts and app modules), ADR-0005 (the Migrator)
