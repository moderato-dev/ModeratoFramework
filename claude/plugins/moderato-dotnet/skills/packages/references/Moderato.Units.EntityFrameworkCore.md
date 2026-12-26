# Moderato.Units.EntityFrameworkCore

Each entity declares the unit type that owns its rows; a key column, an index, a query filter and a save guard follow. With and without tenants.

## Install
1. `<ModeratoUnits>true</ModeratoUnits>` (next to `Moderato.Layer.Infrastructure.EfCore`), or `<PackageReference Include="Moderato.Units.EntityFrameworkCore" />`
2. Host: `builder.AddModeratoUnits(units => ...)` ([Moderato.Units.AspNetCore](Moderato.Units.AspNetCore.md)). Module `AddXDatabase`: `options.UseSqlServer(...).UseUnitIsolation()`.
3. The DbContext implements `IUnitIsolatedDbContext`: `public UnitIsolation UnitIsolation { get; } = new(unitContext);`

## Use
<!-- snippet: unit-mapping unit-type-mapping unit-owned-mapping -->
```csharp
// Banking.Infrastructure.Database/BankingDbContext.Units.cs
public sealed partial class BankingDbContext : IUnitIsolatedDbContext
{
    public UnitIsolation UnitIsolation { get; } = new(unitContext);

    private static void MapUnits(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new RegionEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new BranchEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new SafeDepositBoxEntityTypeConfiguration());
        modelBuilder.Entity<Customer>().IsSharedAcrossUnits();   // the same in every branch
        // … Account, Transfer: the same
    }
}

// Banking.Infrastructure.Database/Configurations/BranchEntityTypeConfiguration.cs
internal sealed class BranchEntityTypeConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder) =>
        builder.ToTable("Branches").IsUnit().IsTenantOwned();   // a unit type itself
}

// Banking.Infrastructure.Database/Configurations/SafeDepositBoxEntityTypeConfiguration.cs
internal sealed class SafeDepositBoxEntityTypeConfiguration : IEntityTypeConfiguration<SafeDepositBox>
{
    public void Configure(EntityTypeBuilder<SafeDepositBox> builder)
    {
        builder.ToTable("SafeDepositBoxes");
        builder.IsTenantOwned();
        builder.IsOwnedBy<Branch>()                 // BranchId column, query filter, save guard
            .WithHigherUnitsUpTo<Region>();     // optional: RegionId too, for lists over a region
        builder.HasVersion();
        builder.HasAuditColumns();
    }
}
```

## Model
|Call|Gives|
|-|-|
|`IsOwnedBy<Project>()`|`ProjectId uniqueidentifier NOT NULL` (shadow property, or the entity's own `UnitId ProjectId`), index `(TenantId, ProjectId)` or `(ProjectId)` without tenants, filter `Moderato.Unit:<entity>`|
|`.WithHigherUnitsUpTo<Workspace>()`|Also `WorkspaceId` (and every unit in between), an index per column, a foreign key `(ProjectId, WorkspaceId)` → `(Id, ParentId)` of the project|
|`IsUnit()`|Key `Id`, `ParentId` with a foreign key to the parent type, which is mapped in the same DbContext; `Slug` (unique within the parent), `Name`, `ArchivedAt`, `FormerSlugs`|
|`IsSharedAcrossUnits()`|Nothing in the database: says that every unit sees the rows|
|`UnitOwnership.KeyOf<Project>()`|`"ProjectId"`, for an index of the module: `(TenantId, ProjectId, <sort column>)`|

## Lists over several units
|Call|Gives|
|-|-|
|`services.AddUnitTree<TDbContext>(units => units.ReserveOldSlugs())`|`IUnits` (create, rename, archive, restore) and `IUnitTree`: the units this DbContext maps with `IsUnit()`, in memory per tenant. A saved unit shows at once, another instance's within a second; after `ExecuteUpdate` or SQL on units: `Evict()`|
|`db.Workspaces.WhereVisible(visible)`|The units with the permission, also through a role on a higher unit; without archived ones (`hasArchived: true`: with)|
|`db.Items.AcrossUnits(visible.Below<Workspace>())`|The rows of the visible units below the scope's workspace|
|`db.Items.AcrossUnits(visible)`|The rows of every visible unit of the tenant; the scope is in no unit|

`visible` = `VisibleUnits` from `IUnitAccess` ([Moderato.Units.Abstractions](Moderato.Units.Abstractions.md)). `AcrossUnits` starts at the `DbSet`, is untracked and keeps the tenant filter.

|Case|Result|
|-|-|
|Permission on the whole tenant, or on the higher unit of the list|No unit list in the SQL; the higher key alone when the row stores it|
|A higher unit the row does not store|`IN` over the units below it, at most 1,000; more: `InvalidOperationException`, store it with `WithHigherUnitsUpTo`|
|No unit with the permission|No rows|
|`AcrossUnits(visible)` in a scope with a unit; `Below<T>()` without a `T` in the scope, or `T` not above the owner|`InvalidOperationException`|
|The same entity a second time in the query; `ExecuteUpdate`, `ExecuteDelete`, `Include("text")`|`InvalidOperationException`|

## Behaviour
|Case|Result|
|-|-|
|Query, `Include`, `Find`, `ExecuteUpdate`, `ExecuteDelete`|Only rows of the scope's unit, each entity on its own level|
|Scope in a workspace, query on project-owned rows|`InvalidOperationException`: no project. In no unit: the same|
|Scope in a project, query on workspace-owned rows|The rows of its workspace|
|Insert|Own and higher units stamped; an explicit other unit throws|
|Update or delete of a row of another or an unknown unit; changing a row's unit|`InvalidOperationException` before anything is sent|
|Write in an archived unit, or below one: `SaveChanges`, `ExecuteUpdate`, `ExecuteDelete`|`UnitArchivedException`|
|`RenameAsync` with another slug, without a choice for old slugs in `AddUnitTree`|`InvalidOperationException`; only the name can change|
|`IgnoreQueryFilters()`, or names starting with `Moderato.Unit`|`InvalidOperationException`; `IgnoreQueryFilters(["SoftDelete"])` keeps the filter|
|`TenantIsolation.BypassForHostMaintenance`|Opens the tenant filter only; the unit filter stays|
|`IsOwnedBy` without `UseUnitIsolation()`|Every query on the row throws (fail closed)|
|`IsOwnedBy` or `IsUnit` without `IsTenantOwned()` on an `ITenantIsolatedDbContext`|`InvalidOperationException` when the model is built|
|A stored higher unit that is not the parent|The database refuses it (foreign key)|

- Owned child tables need no declaration: loaded and saved through their owner.
- Raw SQL (`SqlQuery`, `ExecuteSql`) is not filtered.

## Rules
- [Roles per unit and lists over units](../../dotnet-backend/references/units-access.md) · [Units](../../dotnet-backend/references/units.md): which level, higher units or not, the migration · [Create, rename, archive](../../dotnet-backend/references/units-lifecycle.md)
