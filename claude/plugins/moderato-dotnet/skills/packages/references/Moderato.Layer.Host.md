# Moderato.Layer.Host

Everything the host needs to wire the implementations once: modules, service defaults, execution context, tenancy, auditing, messaging (in-process) and jobs (in-memory).

## Install
1. `<PackageReference Include="Moderato.Layer.Host" />` in the host project.
2. Cloud adapters stay opt-in: add [Moderato.Messaging.AzureServiceBus](Moderato.Messaging.AzureServiceBus.md) and [Moderato.Jobs.Hangfire](Moderato.Jobs.Hangfire.md) when the hosting profile needs them.

## Use
```xml
<!-- Banking.Host.csproj -->
<PackageReference Include="Moderato.Layer.Host" />
<ProjectReference Include="../Banking/Banking.Module/Banking.Module.csproj" />
```

|Part|Why here|
|-|-|
|[Moderato.Modularity](Moderato.Modularity.md)|`AddModule<T>()`|
|[Moderato.Modularity.Generators](Moderato.Modularity.Generators.md)|`AddReferencedModules()` in the web host's `Setup/<App>Modules.cs`, a worker's `AppModules.cs`|
|[Moderato.ServiceDefaults](Moderato.ServiceDefaults.md)|OpenTelemetry, health checks, `ValidateOnBuild`|
|[Moderato.Context](Moderato.Context.md)|Context propagation over requests, jobs, messages|
|[Moderato.MultiTenancy](Moderato.MultiTenancy.md)|`ITenantContext` implementation; added by `ModeratoMultiTenancy=true` (Moderato.Sdk), not bundled|
|[Moderato.Auditing](Moderato.Auditing.md)|Audit scopes, policy|
|[Moderato.Messaging](Moderato.Messaging.md) + [Moderato.Messaging.InProcess](Moderato.Messaging.InProcess.md)|Dispatch, relay, in-process transport|
|[Moderato.Jobs](Moderato.Jobs.md) + [Moderato.Jobs.InMemory](Moderato.Jobs.InMemory.md)|Job runtime, in-memory provider|

## Rules
- Worker host (`<App>.Worker`): the same package and modules on `Host.CreateApplicationBuilder`, no HTTP parts (ADR-0044).
- The HTTP parts (`MapModules`, problem details, tenant resolution) reach the host through the modules' `Moderato.Layer.Api`.
- Reusable modules (e.g. [Moderato.Modules.Audit](Moderato.Modules.Audit.md)) are referenced separately.
- [Platform](../../dotnet-backend/references/platform.md)
