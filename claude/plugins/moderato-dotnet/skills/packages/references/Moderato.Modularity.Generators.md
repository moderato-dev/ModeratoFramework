# Moderato.Modularity.Generators

Incremental source generator: `builder.AddReferencedModules()` in a host project adds every module the project references, as explicit `builder.AddModule<T>()` lines in the generated `AppModules.g.cs` (found at compile time, no runtime scanning: ADR-0019, ADR-0044). Emits nothing in a project that does not call it. No runtime dependency.

## Install
1. Via `Moderato.Layer.Host` in each host project (web host, worker host), or `<PackageReference Include="Moderato.Modularity.Generators" />`.
2. The host references the module projects (`<ProjectReference Include="../*/*.Module/*.Module.csproj" />`); its `AppModules.cs` calls the method.

## Use
```csharp
// <App>.Host/AppModules.cs — Program.cs calls builder.AddAppModules()
internal static class AppModules
{
    public static IHostApplicationBuilder AddAppModules(this IHostApplicationBuilder builder)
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

## Behaviour
|Case|Result|
|-|-|
|Module found|Public, non-abstract, non-generic class implementing `IModule` with a public parameterless constructor, in a referenced assembly (also transitively, e.g. through a package)|
|Order|By fully qualified type name|
|Framework module (`IFrameworkModule`, e.g. the audit module)|Left out: it takes options (`AddAuditModule(...)`)|
|Module declared in the host project itself|Left out (a host has no modules of its own)|
|Project does not call `AddReferencedModules()`|No generated file; calling it without the generator does not compile|
|Module added twice (generated and by hand)|`AddModule` throws at start|

## Eject
A host that runs a subset of the modules: copy the generated body into `AppModules.cs` in place of the `AddReferencedModules()` call and delete the lines it does not run. `HostConventions.EverySubscriptionAndJobHasAHost` (`Moderato.Testing.Architecture`) checks that every subscription and job still has a host.

## Rules
- [Architecture: wiring](../../dotnet-backend/references/architecture.md)
- ADR-0019 (compile-time generation), ADR-0044 (hosts and app modules)
