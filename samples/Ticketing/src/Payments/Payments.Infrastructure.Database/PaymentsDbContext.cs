using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.EntityFrameworkCore.StronglyTypedValues;
using Moderato.MultiTenancy.Abstractions;
using Moderato.StronglyTypedValues;
using Payments.Domain.Payments;
using Payments.Domain.Shared;
using Payments.Domain.Shared.Payments;

namespace Payments.Infrastructure.Database;

/// <summary>
/// The module's DbContext: schema <c>payments</c>, typed IDs, tenant isolation, the framework's outbox, inbox and
/// idempotency tables, and the payments. The tables are created by the migrations, never by EF Core.
/// </summary>
public sealed class PaymentsDbContext(
    DbContextOptions<PaymentsDbContext> options,
    ITenantContext tenantContext,
    IEnumerable<IStronglyTypedValueCatalog> catalogs
) : DbContext(options),
    ITenantIsolatedDbContext
{
    /// <inheritdoc />
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    internal DbSet<Payment> Payments => Set<Payment>();

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(catalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(PaymentsNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        modelBuilder.Entity<Payment>(payment =>
        {
            payment.ToTable("Payments");
            payment.Property(p => p.CustomerId).HasMaxLength(PaymentConstants.CustomerIdMaxLength);
            payment.Property(p => p.Currency).HasMaxLength(PaymentConstants.CurrencyLength).IsUnicode(false);
            payment.Property(p => p.State).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
            payment.Property(p => p.ProviderReference).HasMaxLength(
                PaymentConstants.ProviderReferenceMaxLength).IsUnicode(false);
            payment.Property(p => p.RedirectUrl).HasMaxLength(StringLengths.Url).IsUnicode(false);
            payment.Property(p => p.FailureReason).HasMaxLength(PaymentConstants.ReasonMaxLength);
            payment.Property(p => p.RefundReason).HasMaxLength(PaymentConstants.ReasonMaxLength);
            payment.Property(p => p.RefundReference).HasMaxLength(
                PaymentConstants.ProviderReferenceMaxLength).IsUnicode(
                false);
            // EF Core's JSON array of event IDs
            payment.PrimitiveCollection(p => p.ProviderEvents).HasColumnType("nvarchar(max)");
            payment.HasVersion();
            payment.IsTenantOwned();
            payment.HasAuditColumns();
        });
    }
}
