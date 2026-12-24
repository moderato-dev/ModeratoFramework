# Moderato.EntityFrameworkCore.MultiTenancy

Tenant column strategy: rows marked tenant-owned get a `TenantId` column, a global query filter on the scope's tenant (another tenant's row does not exist: 404) and a save guard that stamps the tenant and refuses cross-tenant writes.

## Install
1. `<PackageReference Include="Moderato.EntityFrameworkCore.MultiTenancy" />` (or via `Moderato.Layer.Infrastructure.EfCore`)
2. Host: `services.AddModeratoMultiTenancy(...)` ([Moderato.MultiTenancy](Moderato.MultiTenancy.md)). Module `AddXDatabase`: `options.UseSqlServer(...).UseTenantIsolation()`.
3. The DbContext implements `ITenantIsolatedDbContext`; each tenant-owned aggregate and its owned child tables call `IsTenantOwned()`.

## Use
```csharp
public sealed class NotesDbContext(
    DbContextOptions<NotesDbContext> options,
    ITenantContext tenantContext
)
    : DbContext(options), ITenantIsolatedDbContext
{
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Folder>();                                 // global: not marked
        modelBuilder.Entity<Note>(note =>
        {
            note.IsTenantOwned();                                      // explicit per type, no scanning
            note.OwnsMany(n => n.Comments, comment =>                  // owned child table: column + guard,
            {                                                          // filtered through its owner
                comment.ToTable("NoteComments");
                comment.IsTenantOwned();
            });
        });
    }
}

services.AddDbContext<NotesDbContext>(options => options.UseSqlServer(connectionString).UseTenantIsolation());

// Handlers and repositories do nothing: queries are filtered, inserts stamped
var note = await db.Notes.SingleOrDefaultAsync(n => n.Id == id, cancellationToken);   // other tenant's: null → 404

// Host-scope maintenance (cross-tenant administration, data repair): the only bypass, greppable
using (db.TenantIsolation.BypassForHostMaintenance("Tenant data migration 0003: default roles"))
{
    var all = await db.Notes.ToListAsync(cancellationToken);                          // every tenant
    db.Entry(added).Property(TenantOwnership.TenantIdProperty).CurrentValue = tenantId;  // inserts name their tenant
    await db.SaveChangesAsync(cancellationToken);
}
```

## Model
|Part|What|
|-|-|
|`TenantId` shadow property|`TenantId` via `TenantIdConverter`, `uniqueidentifier NOT NULL`, indexed (a text column of before ADR-0064: `TenantIdMigration`, [Moderato.Migrations](Moderato.Migrations.md)). Rows and mapping code stay tenant-free|
|Query filter `Moderato.Tenant`|`TenantId = @tenant`, read from the DbContext running the query: one cached model for all tenants|
|SQL|`WHERE [n].[TenantId] = @ef_filter__FilterTenantId` (sargable, no catch-all `OR`); bypassed: no tenant predicate|
|Composite indexes|`(TenantId, …)` per query need: the module's own `HasIndex`|
|Owned child table|`TenantId` column, index and save guard; no filter of its own (EF Core has none for owned types): loaded only through its tenant-owned owner|

## Behaviour
|Case|Result|
|-|-|
|Query in a tenant scope, incl. `Include`, `Find`, `ExecuteUpdate`/`ExecuteDelete`|Only that tenant's rows|
|Query on tenant-owned rows in host scope|`InvalidOperationException` (a bug: resolve the tenant or bypass)|
|Query on global rows in host scope|Unfiltered|
|`IgnoreQueryFilters()`, or names including `Moderato.Tenant`|`InvalidOperationException` when compiled; `IgnoreQueryFilters(["SoftDelete"])` keeps the tenant filter|
|Insert in a tenant scope|Tenant stamped; an explicit other tenant throws|
|Update/delete of a row of another or an unknown tenant (attached, never loaded)|`InvalidOperationException` before anything is sent|
|Changing a row's tenant|`InvalidOperationException`, also when bypassed|
|Any write of a tenant-owned row in host scope|`InvalidOperationException`|
|Bypassed: read/update/delete any tenant; insert|Allowed; an insert without an explicit tenant throws|
|`BypassForHostMaintenance` in a tenant scope, without a reason, nested|`InvalidOperationException` / `ArgumentException` / `InvalidOperationException`|
|`IsTenantOwned()` without `UseTenantIsolation()`|Every query on the row throws (fail closed)|
|`UseTenantIsolation()` on a DbContext that is not `ITenantIsolatedDbContext`|`InvalidOperationException` when the model is built|

- Exceptions, not results: a cross-tenant write is a bug, never a business outcome. Another tenant's data is simply not found.
- Raw SQL (`SqlQuery`, `ExecuteSql`) is not filtered: add `TenantId = @tenant` yourself. `FromSql` on a tenant-owned set is.
- Tenant data migrations: a scope per tenant (`TenantContextAccessor.Set`) is preferred over the bypass.
- Named filters only: an anonymous `HasQueryFilter(...)` on a tenant-owned row fails the model build; name it (`HasQueryFilter("SoftDelete", ...)`).

## Configure
|Setting|Default|Meaning|
|-|-|-|
|—|—|No options; the strategy is per project (database per tenant needs none of this)|

## Rules
- [Multitenancy](../../dotnet-backend/references/multitenancy.md) · [Data access](../../dotnet-backend/references/data-access.md)
- Domain and application code never see tenants; other tenant's data → 404.
