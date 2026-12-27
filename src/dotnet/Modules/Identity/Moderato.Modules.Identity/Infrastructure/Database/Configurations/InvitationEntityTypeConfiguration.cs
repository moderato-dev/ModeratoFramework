using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Moderato.Modules.Identity.Infrastructure.Database.Configurations;

internal sealed class InvitationEntityTypeConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> builder)
    {
        builder.ToTable(IdentityModuleTables.InvitationsTableName);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.TokenHash)
            .HasMaxLength(64)
            .UseCollation(IdentityModuleTables.KeyCollation)
            .IsConcurrencyToken();
        builder.Property(i => i.RoleList).HasColumnType(IdentityModuleTables.Unbounded);
        builder.Ignore(i => i.Roles);
        builder.HasIndex(i => i.TokenHash).IsUnique();
        builder.HasIndex(i => i.Email, IdentityModuleTables.InvitationEmailIndex).IsUnique();
    }
}
