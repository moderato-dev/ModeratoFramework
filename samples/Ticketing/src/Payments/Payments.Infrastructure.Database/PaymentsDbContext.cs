using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Idempotency.EntityFrameworkCore;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.StronglyTypedValues;
using Moderato.StronglyTypedValues.EntityFrameworkCore;
using Payments.Domain.Payments;
using Payments.Domain.Shared;
using Payments.Infrastructure.Database.Configurations;

namespace Payments.Infrastructure.Database;

public sealed class PaymentsDbContext(
    DbContextOptions<PaymentsDbContext> options,
    ITenantContext tenantContext,
    IEnumerable<IStronglyTypedValueCatalog> catalogs
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    internal DbSet<Payment> Payments => Set<Payment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(catalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(PaymentsNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        modelBuilder.ApplyConfiguration(new PaymentEntityTypeConfiguration());
    }
}
