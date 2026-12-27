# Moderato.Modularity

`IModule` and `builder.AddModule<T>()`: the host installs each business module explicitly, in order, and keeps a registry of them for the edge packages. No scanning. Depends only on the DI, Configuration and Hosting abstractions.

## Install
1. `<PackageReference Include="Moderato.Modularity" />` (or via `Moderato.Layer.Api`)
2. Per module, in the web host's `Setup/<App>Modules.cs` (a worker's `AppModules.cs`): `builder.AddModule<BankingModule>()`, or all referenced modules at once with `builder.AddReferencedModules()` ([Moderato.Modularity.Generators](Moderato.Modularity.Generators.md)).

## Use
```csharp
// The smallest module (Banking's full one: example-module.md)
public sealed class BankingModule : IModule
{
    public string Name => "banking";   // one source: schema, messaging, jobs, audit policy

    public void Install(IServiceCollection services, IConfiguration configuration) =>
        services.AddSingleton(new BankingService(configuration["Banking:Greeting"] ?? "none"));
}

// Host
builder.AddModule<ReservationsModule>().AddModule<BankingModule>();

// Edge packages: per module, in the order added
var modules = app.Services.GetRequiredService<IModuleRegistry>().Modules;   // after Build
var modules = builder.GetModuleRegistry().Modules;                          // while building
```

|Member|Meaning|
|-|-|
|`IModule.Name`|Stable camelCase name (`ModuleName.Pattern` = `^[a-z][a-zA-Z0-9]*$`); unique per host|
|`IModule.Install(services, configuration)`|Registers the module's services; called once, immediately, by `AddModule`|
|`AddModule<TModule>()`|`TModule : class, IModule, new()`; returns the builder for chaining|
|`IModuleRegistry.Modules`|Installed module instances, in the order added (singleton)|
|`GetModuleRegistry()`|The same registry before `Build()`|
|`ModuleName.IsValid(name)`|The name rule, for packages that take a module name|
|`ModuleName.ToKebabCase(name)`|The name in routes, permissions and the API client: `hrModule` → `hr-module`, `oAuth2Clients` → `o-auth-2-clients` (a run of digits is a word), as the templates and `gen:feature` spell it|
|`IFrameworkModule`|Marker for the framework's reusable modules (`Moderato.Modules.*`): mounted under `/api/moderato/<module>`; never in an app module|

## Behaviour
|Case|Result|
|-|-|
|Same module type added twice|`InvalidOperationException`, nothing installed|
|Two modules with the same `Name`|`InvalidOperationException`, nothing installed|
|`Name` not camelCase (`Banking`, `customer-care`)|`InvalidOperationException`|

## Core and edges (ADR-0044)
|Part|What|Who calls it|
|-|-|-|
|Core: `IModule.Install`|Handlers, database, messaging and job declarations|Every host (`AddModule`)|
|Web edge: `IModuleWithEndpoints` (`Moderato.AspNetCore.Endpoints`)|Relative routes|Web host: `MapModules()` mounts it at `/api/<module>`|
|Worker edge|The subscriptions and jobs the core declares|The host whose adapters receive (worker host, or the web host when `Host:BackgroundWork` = `InProcess`)|

A new edge (functions, gRPC) comes as an `IModuleWith<Edge>` interface in its edge package plus the host that calls it; `IModule` stays as it is.

## Rules
- [Architecture: wiring](../../dotnet-backend/references/architecture.md)
- [Example: module wiring](../../dotnet-backend/references/example-module.md)
- ADR-0001 (explicit wiring), ADR-0012 (package structure), ADR-0044 (edges and hosts)
