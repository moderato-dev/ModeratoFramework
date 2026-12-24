# Moderato.Layer.Module

For `<M>.Module`: the packages the module's `IModule` registers with, in one reference (ADR-0042).

## Install
1. `<PackageReference Include="Moderato.Layer.Module" />` in `<M>.Module`.
2. No registration: the module's `Install` calls the parts.

## Use
```xml
<!-- Banking.Module.csproj -->
<PackageReference Include="Moderato.Layer.Module" />
```

|Part|Why here|
|-|-|
|[Moderato.Modularity](Moderato.Modularity.md)|`IModule`|
|[Moderato.Messaging](Moderato.Messaging.md)|`AddMessaging` (publications, subscriptions)|
|[Moderato.Jobs](Moderato.Jobs.md)|Jobs and recurring declarations|
|[Moderato.Auditing](Moderato.Auditing.md)|`AddAuditPolicy`|
|[Moderato.Settings](Moderato.Settings.md)|`AddSettings<T>`|
|[Moderato.Localization](Moderato.Localization.md)|The module's translations|

## Rules
- [Architecture](../../dotnet-backend/references/architecture.md)
