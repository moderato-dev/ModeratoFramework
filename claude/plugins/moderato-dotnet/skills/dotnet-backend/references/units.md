# Units

A unit = a part of an organisation with its own data, below the tenant or in an app without tenants (ADR-0065). The app names its unit types (workspace and project, region and branch); the framework only knows units. No units in the app → skip this page.

- Opt-in: `<ModeratoUnits>true</ModeratoUnits>` in `Directory.Build.props` (packages, [Moderato.Sdk](../../packages/references/Moderato.Sdk.md)), `builder.AddModeratoUnits(units => ...)` in the web host ([how a request names its unit](units-lifecycle.md)), `services.AddModeratoUnitResolution(...)` in the module fixture (`ConfigureServices`), `services.AddModeratoUnits()` in a worker.
- Unit types: in the `Application.Contracts` of the module that manages them, so other modules can own data by them:
<!-- snippet: unit-types -->
```csharp
// Banking.Application.Contracts/Branches/BranchUnits.cs
public sealed class Region : Unit;
public sealed class Branch : Unit<Region>;
```
- Every entity declares its level in its module's DbContext, once:

|The rows belong to|Declare|
|-|-|
|One unit|`IsOwnedBy<Branch>()`|
|The whole tenant (or app): the same in every unit|`IsSharedAcrossUnits()`|
|(a unit type itself)|`IsUnit()`|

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
- `IsOwnedBy` does not replace `IsTenantOwned()`: with tenants an entity has both (the model fails without). The DbContext implements `IUnitIsolatedDbContext` (`UnitIsolation UnitIsolation { get; } = new(unitContext)`) and is registered with `.UseUnitIsolation()`.
- The filter works on read and write and has no off switch, also not during host maintenance. No unit where one is needed throws. A list over several units → [units-access.md](units-access.md); other work → a scope per unit. Another unit's row does not exist → 404.
- Domain and application code never see the unit; `EF.Property<UnitId>(row, UnitOwnership.KeyOf<Branch>())` in a read store that needs it.
- Raw SQL is not filtered: name the tenant and the unit in it, and pass the type to `QueriesKeepTheIsolationFilters(typeof(...))`.

## Store higher units too?
|Situation|Choice|
|-|-|
|Listed only inside its own unit, or units move often|Own unit only (`IsOwnedBy`)|
|Large lists over a higher unit ("everything in my region")|`.WithHigherUnitsUpTo<Region>()`: every unit in between is stored too|

With higher units the database refuses a combination that does not exist: a foreign key over the unit and its parent. The migration:
<!-- snippet: unit-migration -->
```csharp
// Banking.Database.Migrations/Migrations/M_20261224_0001_CreateSafeDepositBoxesTable.cs
public override void Up()
{
    Create.Table("Regions").InSchema(SchemaName)
        .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Regions")
        .WithColumn("TenantId").AsGuid().NotNullable().Indexed("IX_Regions_TenantId")
        .WithColumn("Slug").AsAnsiString(63).NotNullable()
        .WithColumn("Name").AsString(128).NotNullable()
        .WithColumn("ArchivedAt").AsDateTimeOffset().Nullable()
        .WithColumn("FormerSlugs").AsAnsiString(int.MaxValue).Nullable();
    Create.Index("IX_Regions_TenantId_Slug").OnTable("Regions").InSchema(SchemaName)
        .OnColumn("TenantId").Ascending().OnColumn("Slug").Ascending().WithOptions().Unique();
    Create.Table("Branches").InSchema(SchemaName)
        .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Branches")
        .WithColumn("TenantId").AsGuid().NotNullable().Indexed("IX_Branches_TenantId")
        .WithColumn("ParentId").AsGuid().NotNullable()
            .ForeignKey("FK_Branches_Regions", SchemaName, "Regions", "Id")
        // … Slug, Name, ArchivedAt, FormerSlugs: as Regions
    Create.Index("IX_Branches_ParentId_Slug").OnTable("Branches").InSchema(SchemaName)
        .OnColumn("ParentId").Ascending().OnColumn("Slug").Ascending().WithOptions().Unique();
    Create.UniqueConstraint("AK_Branches_Id_ParentId").OnTable("Branches").WithSchema(SchemaName)
        .Columns("Id", "ParentId");
    Create.Table("SafeDepositBoxes").InSchema(SchemaName)
        .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_SafeDepositBoxes")
        .WithColumn("TenantId").AsGuid().NotNullable()
        .WithColumn("BranchId").AsGuid().NotNullable()
        .WithColumn("RegionId").AsGuid().NotNullable()
        // … its own columns
    // both units together; ON UPDATE CASCADE: a branch that moves to another region takes its rows along
    Create.ForeignKey("FK_SafeDepositBoxes_Branches")
        .FromTable("SafeDepositBoxes").InSchema(SchemaName).ForeignColumns("BranchId", "RegionId")
        .ToTable("Branches").InSchema(SchemaName).PrimaryColumns("Id", "ParentId")
        .OnUpdate(Rule.Cascade);
    // … an index per stored unit: (TenantId, BranchId) and (TenantId, RegionId)
}
```

Moving a unit is the app's rule. Own unit only: one row changes (the unit's `ParentId`). With higher units: `ON UPDATE CASCADE` as above changes the rows below in the same statement (`ExecuteUpdateAsync` on the unit; EF Core cannot change `ParentId` on a tracked unit then). After it: `IUnitTree.Evict()`, so rights follow at once. SQL Server refuses two cascade paths to one table: with more than one higher unit stored, update the rows yourself.

Create, rename, archive, the unit in the path: [units-lifecycle.md](units-lifecycle.md). Roles per unit, who sees which unit, lists over several units: [units-access.md](units-access.md).

## The unit of a scope
The framework sets it from the request, job or message. By hand (a test, a scope per unit), once, with every unit above it:
<!-- snippet: in-unit -->
```csharp
// Banking.IntegrationTests/SafeDepositBoxes/KeepingBoxesInTheirBranch.cs
private Task<T> InBranchAsync<T>(UnitId region, UnitId branch, Func<BankingDbContext, Task<T>> work) =>
    api.InTenantAsync(BankingApi.Acme, services =>
    {
        services.GetRequiredService<UnitContextAccessor>()
            .Set(UnitPath.Of<Region>(region).Then<Branch>(branch));
        return work(services.GetRequiredService<BankingDbContext>());
    });
```
Known id only: `UnitPath.Find(await unitTree.GetAsync(ct), unitId)`.

## Tests
- `UnitAssert.EveryEntityDeclaresItsUnit<TDbContext>` and `QueriesKeepTheIsolationFilters()` ([convention-tests.md](../../dotnet-testing/references/convention-tests.md)); both are generated per module.
- Each scenario on unit-owned data asserts that another unit does not see it; a list over units also that a unit without the permission is left out.
