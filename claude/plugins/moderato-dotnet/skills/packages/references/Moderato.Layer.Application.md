# Moderato.Layer.Application

Everything a module's `<M>.Application` handlers need: results and the abstractions of tenant, user, audit, jobs and messaging, plus localization. The implementations are wired once in the host ([Moderato.Layer.Host](Moderato.Layer.Host.md)).

## Install
1. `<PackageReference Include="Moderato.Layer.Application" />` in `<M>.Application`.

## Use
```xml
<!-- Banking.Application.csproj -->
<PackageReference Include="Moderato.Layer.Application" />
<ProjectReference Include="../Banking.Domain/Banking.Domain.csproj" />
<ProjectReference Include="../Banking.Application.Contracts/Banking.Application.Contracts.csproj" />
```

|Part|Why here|
|-|-|
|[Moderato.Results](Moderato.Results.md)|Handlers return `Result`|
|[Moderato.Context](Moderato.Context.md)|`ICurrentUser`|
|[Moderato.Authorization](Moderato.Authorization.md)|`IAuthorizationService.CanAsync`, resource handlers|
|[Moderato.MultiTenancy.Abstractions](Moderato.MultiTenancy.Abstractions.md)|`ITenantContext`; added by `ModeratoMultiTenancy=true` (Moderato.Sdk), not bundled|
|[Moderato.Auditing.Abstractions](Moderato.Auditing.Abstractions.md)|Audit scopes, `IAuditRecordSink`|
|[Moderato.Jobs.Abstractions](Moderato.Jobs.Abstractions.md)|`IJobScheduler`|
|[Moderato.Messaging.Abstractions](Moderato.Messaging.Abstractions.md)|`IOutbox`, event handlers|
|[Moderato.Settings.Abstractions](Moderato.Settings.Abstractions.md)|`ISettingsWriter`|
|[Moderato.Localization](Moderato.Localization.md)|Register the generated messages; `IStringLocalizer`|

## Rules
- Handlers see abstractions only; no EF Core, no ASP.NET Core web framework here (the authorization core is host-neutral).
- [Architecture](../../dotnet-backend/references/architecture.md)
