using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Moderato.Modules.Settings.Infrastructure.Database.Configurations;

internal sealed class SettingsRevisionEntityTypeConfiguration : IEntityTypeConfiguration<SettingsRevisionRow>
{
    public void Configure(EntityTypeBuilder<SettingsRevisionRow> builder)
    {
        builder.ToTable(SettingsTables.RevisionTableName);
        builder.HasKey(r => r.Id).HasName($"PK_{SettingsTables.RevisionTableName}");
        builder.Property(r => r.Id).ValueGeneratedNever();
    }
}
