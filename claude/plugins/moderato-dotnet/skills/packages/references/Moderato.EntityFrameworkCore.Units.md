# Moderato.EntityFrameworkCore.Units

Each entity declares the unit type that owns its rows; a key column, an index, a query filter and a save guard follow. With and without tenants.

## Install
1. `<ModeratoUnits>true</ModeratoUnits>` (next to `Moderato.Layer.Infrastructure.EfCore`), or `<PackageReference Include="Moderato.EntityFrameworkCore.Units" />`
2. Host: `builder.Services.AddModeratoUnits()` ([Moderato.Units](Moderato.Units.md)). Module `AddXDatabase`: `options.UseSqlServer(...).UseUnitIsolation()`.
3. The DbContext implements `IUnitIsolatedDbContext`: `public UnitIsolation UnitIsolation { get; } = new(unitContext);`

## Use
<!-- snippet: unit-mapping -->
```csharp
// Banking.Infrastructure.Database/BankingDbContext.Units.cs
public sealed partial class BankingDbContext : IUnitIsolatedDbContext
{
    public UnitIsolation UnitIsolation { get; } = new(unitContext);

    private static void MapUnits(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Region>().ToTable("Regions").IsUnit().IsTenantOwned();
        modelBuilder.Entity<Branch>().ToTable("Branches").IsUnit().IsTenantOwned();
        modelBuilder.Entity<SafeDepositBox>(box =>
        {
            box.ToTable("SafeDepositBoxes");
            box.IsTenantOwned();
            box.IsOwnedBy<Branch>()                 // BranchId column, query filter, save guard
                .WithHigherUnitsUpTo<Region>();     // optional: RegionId too, for lists over a region
            box.HasVersion();
            box.HasAuditColumns();
        });
        modelBuilder.Entity<Customer>().IsSharedAcrossUnits();   // the same in every branch
        // … Account, Transfer: the same
    }
}
```

## Model
|Call|Gives|
|-|-|
|`IsOwnedBy<Project>()`|`ProjectId uniqueidentifier NOT NULL` (shadow property, or the entity's own `UnitId ProjectId`), index `(TenantId, ProjectId)` or `(ProjectId)` without tenants, filter `Moderato.Unit`|
|`.WithHigherUnitsUpTo<Workspace>()`|Also `WorkspaceId` (and every unit in between), an index per column, a foreign key `(ProjectId, WorkspaceId)` → `(Id, ParentId)` of the project|
|`IsUnit()`|Key `Id`, `ParentId` with a foreign key to the parent type, which is mapped in the same DbContext|
|`IsSharedAcrossUnits()`|Nothing in the database: says that every unit sees the rows|
|`UnitOwnership.KeyOf<Project>()`|`"ProjectId"`, for an index of the module: `(TenantId, ProjectId, <sort column>)`|

## Behaviour
|Case|Result|
|-|-|
|Query, `Include`, `Find`, `ExecuteUpdate`, `ExecuteDelete`|Only rows of the scope's unit, each entity on its own level|
|Scope in a workspace, query on project-owned rows|`InvalidOperationException`: no project. In no unit: the same|
|Scope in a project, query on workspace-owned rows|The rows of its workspace|
|Insert|Own and higher units stamped; an explicit other unit throws|
|Update or delete of a row of another or an unknown unit; changing a row's unit|`InvalidOperationException` before anything is sent|
|`IgnoreQueryFilters()`, or names including `Moderato.Unit`|`InvalidOperationException`; `IgnoreQueryFilters(["SoftDelete"])` keeps the filter|
|`TenantIsolation.BypassForHostMaintenance`|Opens the tenant filter only; the unit filter stays|
|`IsOwnedBy` without `UseUnitIsolation()`|Every query on the row throws (fail closed)|
|`IsOwnedBy` or `IsUnit` without `IsTenantOwned()` on an `ITenantIsolatedDbContext`|`InvalidOperationException` when the model is built|
|A stored higher unit that is not the parent|The database refuses it (foreign key)|

- Owned child tables need no declaration: loaded and saved through their owner.
- Raw SQL (`SqlQuery`, `ExecuteSql`) is not filtered.

## Rules
- [Units](../../dotnet-backend/references/units.md): which level, higher units or not, the migration
