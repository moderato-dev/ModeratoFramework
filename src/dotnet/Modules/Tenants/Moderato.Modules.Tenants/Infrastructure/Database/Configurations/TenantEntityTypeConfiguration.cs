using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Modules.Tenants.Domain;

namespace Moderato.Modules.Tenants.Infrastructure.Database.Configurations;

internal sealed class TenantEntityTypeConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable(TenantsTables.TenantsTableName);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Slug).HasMaxLength(TenantsTables.SlugMaxLength).IsUnicode(false);
        builder.HasIndex(t => t.Slug, $"UX_{TenantsTables.TenantsTableName}_Slug").IsUnique();
        builder.Property(t => t.Name).HasMaxLength(StringLengths.Name);
        builder.Property(t => t.ContactName).HasMaxLength(StringLengths.Name);
        builder.Property(t => t.ContactEmail).HasMaxLength(StringLengths.Email);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
        builder.HasVersion();
        builder.HasAuditColumns();
    }
}
