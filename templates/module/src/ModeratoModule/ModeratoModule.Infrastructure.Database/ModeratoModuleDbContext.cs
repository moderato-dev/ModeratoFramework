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

public sealed class ModeratoModuleDbContext(
    DbContextOptions<ModeratoModuleDbContext> options,
    ITenantContext tenantContext,
    IEnumerable<IStronglyTypedValueCatalog> idCatalogs
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(idCatalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ModeratoModuleNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
    }
}
