using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Moderato.Modules.Identity.Infrastructure.Database.Configurations;

internal sealed class SecondStepEntityTypeConfiguration : IEntityTypeConfiguration<SecondStepRow>
{
    public void Configure(EntityTypeBuilder<SecondStepRow> builder)
    {
        builder.ToTable(IdentityModuleTables.SecondStepsTableName);
        builder.HasKey(s => s.UserId);
        builder.Property(s => s.UserId).ValueGeneratedNever();
        builder.Property(s => s.AuthenticatorKey).HasColumnType(IdentityModuleTables.Unbounded);
        builder.Property(s => s.RecoveryCodeHashes).HasColumnType(IdentityModuleTables.Unbounded);
        builder.HasOne<IdentityModuleUser>().WithOne().HasForeignKey<SecondStepRow>(s => s.UserId);
    }
}
