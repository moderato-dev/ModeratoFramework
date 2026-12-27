using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Moderato.Modules.Identity.Infrastructure.Database.Configurations;

internal sealed class UserSessionEntityTypeConfiguration : IEntityTypeConfiguration<UserSessionRow>
{
    public void Configure(EntityTypeBuilder<UserSessionRow> builder)
    {
        builder.ToTable(IdentityModuleTables.UserSessionsTableName);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.SessionId).HasMaxLength(64).UseCollation(IdentityModuleTables.KeyCollation);
        builder.Property(s => s.Scheme).HasMaxLength(IdentityModuleTables.LoginProviderMaxLength);
        builder.Property(s => s.UserAgent).HasMaxLength(512);
        builder.Property(s => s.IpAddress).HasMaxLength(64);
        builder.HasIndex(s => s.SessionId).IsUnique();
        builder.HasIndex(s => new { s.UserId, s.SignedInAt });
        builder.HasIndex(s => s.SignedInAt);
        builder.HasOne<IdentityModuleUser>().WithMany().HasForeignKey(s => s.UserId);
    }
}
