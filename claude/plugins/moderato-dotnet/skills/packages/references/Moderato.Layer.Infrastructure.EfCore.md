# Moderato.Layer.Infrastructure.EfCore

Everything a module's `<M>.Infrastructure.Database` needs on EF Core and SQL Server: typed IDs, concurrency, tenant isolation, outbox/inbox, auditing, idempotency, read store paging, and the messaging runtime the outbox plugs into.

## Install
1. `<PackageReference Include="Moderato.Layer.Infrastructure.EfCore" />` in `<M>.Infrastructure.Database`.
2. Wire each part in the DbContext and the module: see the part's doc. Registration order of DbContext and messaging does not matter (tested: StronglyTypedValues + Concurrency + MultiTenancy + Outbox + Auditing on one DbContext).

## Use
```xml
<!-- Banking.Infrastructure.Database.csproj -->
<PackageReference Include="Moderato.Layer.Infrastructure.EfCore" />
<ProjectReference Include="../Banking.Application/Banking.Application.csproj" />
```

|Part|Why here|
|-|-|
|[Moderato.EntityFrameworkCore.StronglyTypedValues](Moderato.EntityFrameworkCore.StronglyTypedValues.md)|`UseStronglyTypedValues`: converters, identity keys|
|[Moderato.EntityFrameworkCore.Concurrency](Moderato.EntityFrameworkCore.Concurrency.md)|`HasVersion`, `SaveAggregateAsync`, `SaveErrors` (unique index → domain error)|
|[Moderato.EntityFrameworkCore.MultiTenancy](Moderato.EntityFrameworkCore.MultiTenancy.md)|`UseTenantIsolation`, `IsTenantOwned`; added by `ModeratoMultiTenancy=true` (Moderato.Sdk), not bundled|
|[Moderato.EntityFrameworkCore.Outbox](Moderato.EntityFrameworkCore.Outbox.md)|`UseEntityFrameworkOutbox`, inbox|
|[Moderato.EntityFrameworkCore.Auditing](Moderato.EntityFrameworkCore.Auditing.md)|`UseEntityFrameworkAuditing`, `HasAuditColumns`|
|[Moderato.EntityFrameworkCore.Idempotency](Moderato.EntityFrameworkCore.Idempotency.md)|Durable `IIdempotencyStore`|
|[Moderato.EntityFrameworkCore.Querying](Moderato.EntityFrameworkCore.Querying.md)|`WhereIf`, `ToPagedResultAsync` in read stores|
|[Moderato.Messaging](Moderato.Messaging.md)|`AddMessaging`, the runtime the outbox registers into|

## Rules
- Brings `Microsoft.EntityFrameworkCore.SqlServer` as a package dependency (the version Moderato was built and tested with).
- Outbound HTTP adapters (`<M>.Infrastructure.<Integration>`): [Moderato.Http](Moderato.Http.md), not part of this package.
- [Data access](../../dotnet-backend/references/data-access.md)
