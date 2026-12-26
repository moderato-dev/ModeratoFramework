using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Moderato.Modules.AuthorizationServer.Infrastructure.Database.Configurations;

internal sealed class PersonalKeyEntityTypeConfiguration : IEntityTypeConfiguration<PersonalKeyRow>
{
    public void Configure(EntityTypeBuilder<PersonalKeyRow> builder)
    {
        builder.ToTable("PersonalKeys");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.UserId).HasMaxLength(PersonalKeyRow.UserIdMaxLength);
        builder.Property(row => row.Scheme).HasMaxLength(PersonalKeyRow.SchemeMaxLength);
        builder.Property(row => row.Name).HasMaxLength(PersonalKeyRow.NameMaxLength);
        builder.Property(row => row.Prefix).HasMaxLength(PersonalKeyRow.PrefixMaxLength);
        builder.Property(row => row.SecretHash).HasMaxLength(PersonalKeyRow.HashLength).IsFixedLength();
        builder.HasIndex(row => row.UserId);
    }
}
