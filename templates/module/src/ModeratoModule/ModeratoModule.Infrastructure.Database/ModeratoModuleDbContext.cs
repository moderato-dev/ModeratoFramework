using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.StronglyTypedValues;
//#if (!singleTenant)
using Moderato.EntityFrameworkCore.MultiTenancy;
//#endif
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.StronglyTypedValues;
//#if (!singleTenant)
using Moderato.MultiTenancy.Abstractions;
//#endif
using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Infrastructure.Database;

public sealed class ModeratoModuleDbContext(
    DbContextOptions<ModeratoModuleDbContext> options,
//#if (!singleTenant)
    ITenantContext tenantContext,
//#endif
    IEnumerable<IStronglyTypedValueCatalog> idCatalogs
//#if (singleTenant)
) : DbContext(options)
{
//#else
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

//#endif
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
