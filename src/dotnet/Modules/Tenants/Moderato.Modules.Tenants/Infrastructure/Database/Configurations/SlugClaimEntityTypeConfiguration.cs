using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Modules.Tenants.Domain;

namespace Moderato.Modules.Tenants.Infrastructure.Database.Configurations;

internal sealed class SlugClaimEntityTypeConfiguration : IEntityTypeConfiguration<SlugClaim>
{
    public void Configure(EntityTypeBuilder<SlugClaim> builder)
    {
        builder.ToTable(TenantsTables.SlugsTableName);
        builder.HasKey(c => c.Slug);
        builder.Property(c => c.Slug).HasMaxLength(TenantsTables.SlugMaxLength).IsUnicode(false);
        // Two tenants that take the same free slug at the same moment: one wins.
        builder.Property(c => c.TenantId).IsConcurrencyToken();
        builder.Property(c => c.FreeFrom).IsConcurrencyToken();
        builder.HasOne<Tenant>().WithMany().HasForeignKey(c => c.TenantId).OnDelete(DeleteBehavior.NoAction);
        builder.HasAuditColumns();
    }
}
