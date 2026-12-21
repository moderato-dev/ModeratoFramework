using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.StronglyTypedValues;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.StronglyTypedValues;
using Moderato.MultiTenancy.Abstractions;
using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Infrastructure.Database;

/// <summary>
/// The module's DbContext: schema <c>moderatoModule</c>, typed IDs, <c>StringLengths.Default</c> for every string column,
/// tenant isolation, and the framework's outbox, inbox and idempotency tables. The tables are created by the migrations,
/// never by EF Core. EF Core maps the aggregate itself (ADR-0050), configured in <c>OnModelCreating</c> with the rest of
/// the module's conventions; children are owned child tables:
/// <code>
/// modelBuilder.Entity&lt;Order&gt;(order =>
/// {
///     order.ToTable("Orders");
///     order.Property(o => o.Customer).HasMaxLength(StringLengths.Name); // only where not the default
///     order.HasVersion();                    // AggregateRoot.Version (optimistic concurrency); Events not mapped
///     order.IsTenantOwned();                 // TenantId column, query filter, set on insert
///     order.HasAuditColumns();               // CreatedAt/By, ChangedAt/By
///     order.OwnsMany(o => o.Lines, line =>   // child table, loaded and saved with the order
///     {
///         line.ToTable("OrderLines");
///         line.WithOwner().HasForeignKey("OrderId");
///         line.IsTenantOwned();
///         line.HasAuditColumns();
///     });
/// });
/// </code>
/// </summary>
public sealed class ModeratoModuleDbContext(
    DbContextOptions<ModeratoModuleDbContext> options,
    ITenantContext tenantContext,
    IEnumerable<IStronglyTypedValueCatalog> idCatalogs
) : DbContext(options),
    ITenantIsolatedDbContext
{
    /// <inheritdoc />
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(idCatalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ModeratoModuleNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
    }
}
