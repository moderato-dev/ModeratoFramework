using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Moderato.Modules.Identity.Infrastructure.Database.Configurations;

internal sealed class IdentityUserLoginEntityTypeConfiguration : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder)
    {
        builder.Property(l => l.ProviderDisplayName).HasColumnType(IdentityModuleTables.Unbounded);
        builder.Property(l => l.LoginProvider)
            .HasMaxLength(IdentityModuleTables.LoginProviderMaxLength)
            .UseCollation(IdentityModuleTables.KeyCollation);
        builder.Property(l => l.ProviderKey)
            .HasMaxLength(IdentityModuleTables.ProviderKeyMaxLength)
            .UseCollation(IdentityModuleTables.KeyCollation);
    }
}
