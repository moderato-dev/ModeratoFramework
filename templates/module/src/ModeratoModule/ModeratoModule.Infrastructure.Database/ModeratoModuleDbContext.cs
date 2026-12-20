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
/// never by EF Core. An aggregate's storage row is configured in <c>OnModelCreating</c> with the rest of the module's
/// conventions:
/// <code>
/// modelBuilder.Entity&lt;CustomerRow&gt;(customer =>
/// {
///     customer.ToTable("Customers");
///     customer.Property(c => c.Name).HasMaxLength(StringLengths.Name); // only where not the default
///     customer.HasVersion(c => c.Version);   // one version per aggregate root (optimistic concurrency)
///     customer.IsTenantOwned();              // TenantId column, query filter, set on insert
///     customer.HasAuditColumns();            // CreatedAt/By, ChangedAt/By
/// });
/// </code>
/// </summary>
public sealed class ModeratoModuleDbContext(
    DbContextOptions<ModeratoModuleDbContext> options, ITenantContext tenantContext, IEnumerable<IStronglyTypedValueCatalog> idCatalogs)
    : DbContext(options), ITenantIsolatedDbContext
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
