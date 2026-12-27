using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Infrastructure.Database.Configurations;

internal sealed class AppUserRoleEntityTypeConfiguration : IEntityTypeConfiguration<AppUserRoleRow>
{
    public void Configure(EntityTypeBuilder<AppUserRoleRow> builder)
    {
        builder.ToTable(IdentityModuleTables.RolesTableName);
        builder.HasKey(r => r.Id).IsClustered(false);
        builder.HasIndex(r => new { r.UserId, r.UnitId, r.Role }).IsUnique().IsClustered().HasFilter(null);
        builder.HasIndex(r => r.Role);
        builder.HasIndex(r => r.UnitId).HasFilter("[UnitId] IS NOT NULL");
        builder.Property(r => r.Role)
            .HasMaxLength(StringLengths.Default)
            .UseCollation(IdentityModuleTables.KeyCollation);
        builder.HasOne<IdentityModuleUser>().WithMany().HasForeignKey(r => r.UserId);
    }
}
