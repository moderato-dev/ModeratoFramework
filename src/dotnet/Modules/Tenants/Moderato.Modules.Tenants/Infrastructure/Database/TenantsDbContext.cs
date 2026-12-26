using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.Tenants.Domain;
using Moderato.StronglyTypedValues;
using Moderato.StronglyTypedValues.EntityFrameworkCore;
using Moderato.Modules.Tenants.Infrastructure.Database.Configurations;

namespace Moderato.Modules.Tenants.Infrastructure.Database;

// Not tenant-isolated: here the tenant is the domain, and the platform works on all of them.
internal sealed class TenantsDbContext(
    DbContextOptions<TenantsDbContext> options,
    IEnumerable<IStronglyTypedValueCatalog> valueCatalogs
) : DbContext(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<SlugClaim> SlugClaims => Set<SlugClaim>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(valueCatalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(TenantsTables.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyConfiguration(new TenantEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new SlugClaimEntityTypeConfiguration());
    }
}
