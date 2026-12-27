using Microsoft.EntityFrameworkCore;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units.Primitives;

namespace Moderato.Units.EntityFrameworkCore.Tests.Fixtures;

public sealed class Workspace(
    UnitId id,
    UnitSlug slug,
    string name
) : Unit(id, slug, name);

public sealed class Project(
    UnitId id,
    UnitId parentId,
    UnitSlug slug,
    string name
) : Unit<Workspace>(id, parentId, slug, name);

public class BoardDbContext(
    DbContextOptions options,
    IUnitContext unitContext
) : DbContext(options),
    IUnitIsolatedDbContext
{
    public UnitIsolation UnitIsolation { get; } = new(unitContext);

    public DbSet<Item> Items => Set<Item>();

    public DbSet<RoutingRule> RoutingRules => Set<RoutingRule>();

    public DbSet<Report> Reports => Set<Report>();

    public DbSet<Holiday> Holidays => Set<Holiday>();

    public static BoardDbContext Create(UnitPath? unit, string connectionString = "Server=unused;Database=unused") =>
        new(
            new DbContextOptionsBuilder<BoardDbContext>().UseSqlServer(connectionString).UseUnitIsolation().Options,
            new FixedUnitContext(unit));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("board");
        modelBuilder.Entity<Workspace>().IsUnit();
        modelBuilder.Entity<Project>().IsUnit();
        modelBuilder.Entity<RoutingRule>(rule =>
        {
            rule.IsOwnedBy<Workspace>();
            rule.HasMany(r => r.Items).WithOne().HasForeignKey(i => i.RuleId);
        });
        modelBuilder.Entity<Item>().IsOwnedBy<Project>();
        modelBuilder.Entity<Report>().IsOwnedBy<Project>().WithHigherUnitsUpTo<Workspace>();
        modelBuilder.Entity<Holiday>().IsSharedAcrossUnits();
    }
}

public sealed class TenantBoardDbContext(
    DbContextOptions options,
    IUnitContext unitContext,
    ITenantContext tenantContext
) : BoardDbContext(options, unitContext),
    ITenantIsolatedDbContext
{
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    public static TenantBoardDbContext Create(
        TenantId? tenantId,
        UnitPath? unit,
        string connectionString = "Server=unused;Database=unused") =>
        new(
            new DbContextOptionsBuilder<TenantBoardDbContext>()
                .UseSqlServer(connectionString)
                .UseTenantIsolation()
                .UseUnitIsolation()
                .Options,
            new FixedUnitContext(unit),
            new FixedTenantContext(tenantId));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Workspace>().IsTenantOwned();
        modelBuilder.Entity<Project>().IsTenantOwned();
        modelBuilder.Entity<RoutingRule>().IsTenantOwned();
        modelBuilder.Entity<Item>().IsTenantOwned();
        modelBuilder.Entity<Report>().IsTenantOwned();
        modelBuilder.Entity<Holiday>().IsTenantOwned();
    }
}

public sealed class RoutingRule
{
    public long Id { get; set; }

    public string? Text { get; set; }

    public ICollection<Item> Items { get; } = [];
}

public sealed class Item
{
    public long Id { get; set; }

    public long? RuleId { get; set; }

    public string? Text { get; set; }
}

public sealed class Report
{
    public long Id { get; set; }

    public string? Text { get; set; }
}

public sealed class Holiday
{
    public long Id { get; set; }

    public string? Text { get; set; }
}

public sealed class FixedUnitContext(
    UnitPath? path
) : IUnitContext
{
    public UnitPath? Path => path;
}

public sealed class FixedTenantContext(
    TenantId? tenantId
) : ITenantContext
{
    public TenantId? TenantId => tenantId;
}
