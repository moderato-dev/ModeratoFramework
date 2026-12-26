using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Modules.Identity.Domain;

namespace Moderato.Modules.Identity.Infrastructure.Database.Configurations;

internal sealed class UserProfileEntityTypeConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.ToTable(IdentityModuleTables.UserProfilesTableName);
        builder.HasKey(p => p.UserId).HasName(IdentityModuleTables.UserProfileKey);
        builder.Property(p => p.UserId).ValueGeneratedNever();
        builder.Property(p => p.Language).HasMaxLength(StringLengths.Code);
        builder.Property(p => p.TimeZone).HasMaxLength(StringLengths.Code);
        builder.Property(p => p.FieldValues).HasColumnType(IdentityModuleTables.Unbounded);
        builder.Ignore(p => p.Fields);
        builder.HasOne<IdentityModuleUser>().WithOne().HasForeignKey<UserProfile>(p => p.UserId);
        builder.HasVersion();
    }
}
