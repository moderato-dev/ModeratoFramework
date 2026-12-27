using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Modules.Identity.Domain;

namespace Moderato.Modules.Identity.Infrastructure.Database.Configurations;

internal sealed class RoleEntityTypeConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable(IdentityModuleTables.ManagedRolesTableName);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Key).UseCollation(IdentityModuleTables.KeyCollation);
        builder.Property(r => r.Name).HasMaxLength(StringLengths.Name);
        builder.Property(r => r.PermissionList).HasColumnType(IdentityModuleTables.Unbounded);
        builder.Ignore(r => r.Permissions);
        builder.HasIndex(r => r.Key, IdentityModuleTables.RoleKeyIndex).IsUnique();
        builder.HasIndex(r => r.Name, IdentityModuleTables.RoleNameIndex).IsUnique().HasFilter("[Name] IS NOT NULL");
        builder.HasVersion();
        builder.HasAuditColumns();
    }
}
