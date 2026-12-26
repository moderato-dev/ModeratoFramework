using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.Tenants.Domain;
using Moderato.StronglyTypedValues;
using Moderato.StronglyTypedValues.EntityFrameworkCore;

namespace Moderato.Modules.Tenants.Infrastructure.Database;

// Not tenant-isolated: here the tenant is the domain, and the platform works on all of them.
internal sealed class TenantsDbContext(
    DbContextOptions<TenantsDbContext> options,
    IEnumerable<IStronglyTypedValueCatalog> valueCatalogs
) : DbContext(options)
{
    private const int SlugMaxLength = 63;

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
        modelBuilder.Entity<Tenant>(tenant =>
        {
            tenant.ToTable(TenantsTables.TenantsTableName);
            tenant.Property(t => t.Id).ValueGeneratedNever();
            tenant.Property(t => t.Slug).HasMaxLength(SlugMaxLength).IsUnicode(false);
            tenant.HasIndex(t => t.Slug, $"UX_{TenantsTables.TenantsTableName}_Slug").IsUnique();
            tenant.Property(t => t.Name).HasMaxLength(StringLengths.Name);
            tenant.Property(t => t.ContactName).HasMaxLength(StringLengths.Name);
            tenant.Property(t => t.ContactEmail).HasMaxLength(StringLengths.Email);
            tenant.Property(t => t.Status).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            tenant.HasVersion();
            tenant.HasAuditColumns();
        });
        modelBuilder.Entity<SlugClaim>(claim =>
        {
            claim.ToTable(TenantsTables.SlugsTableName);
            claim.HasKey(c => c.Slug);
            claim.Property(c => c.Slug).HasMaxLength(SlugMaxLength).IsUnicode(false);
            // Two tenants that take the same free slug at the same moment: one wins.
            claim.Property(c => c.TenantId).IsConcurrencyToken();
            claim.Property(c => c.FreeFrom).IsConcurrencyToken();
            claim.HasOne<Tenant>().WithMany().HasForeignKey(c => c.TenantId).OnDelete(DeleteBehavior.NoAction);
            claim.HasAuditColumns();
        });
    }
}
