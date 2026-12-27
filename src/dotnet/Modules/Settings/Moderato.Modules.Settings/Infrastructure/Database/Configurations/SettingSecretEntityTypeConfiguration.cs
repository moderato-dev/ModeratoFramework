using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Settings;

namespace Moderato.Modules.Settings.Infrastructure.Database.Configurations;

internal sealed class SettingSecretEntityTypeConfiguration : IEntityTypeConfiguration<SettingSecretRow>
{
    public void Configure(EntityTypeBuilder<SettingSecretRow> builder)
    {
        builder.ToTable(SettingsTables.SecretsTableName);
        builder.HasKey(s => s.Name).HasName($"PK_{SettingsTables.SecretsTableName}");
        builder.Property(s => s.Name).HasMaxLength(ISecretStore.NameMaxLength)
            .UseCollation(SettingsTables.SecretNameCollation);
        builder.Property(s => s.ProtectedValue).HasColumnType("varchar(max)").IsUnicode(false);
    }
}
