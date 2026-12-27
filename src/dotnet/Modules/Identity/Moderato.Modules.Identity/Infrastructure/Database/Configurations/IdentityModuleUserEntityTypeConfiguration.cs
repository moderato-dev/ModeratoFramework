using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Moderato.Modules.Identity.Infrastructure.Database.Configurations;

internal sealed class IdentityModuleUserEntityTypeConfiguration : IEntityTypeConfiguration<IdentityModuleUser>
{
    public void Configure(EntityTypeBuilder<IdentityModuleUser> builder)
    {
        builder.Property(u => u.PasswordHash).HasColumnType(IdentityModuleTables.Unbounded);
        builder.Property(u => u.SecurityStamp).HasColumnType(IdentityModuleTables.Unbounded);
        builder.Property(u => u.ConcurrencyStamp).HasColumnType(IdentityModuleTables.Unbounded);
        builder.Property(u => u.PhoneNumber).HasColumnType(IdentityModuleTables.Unbounded);
        builder.Property<Guid>(IdentityModuleTables.SessionStampColumn);
    }
}
