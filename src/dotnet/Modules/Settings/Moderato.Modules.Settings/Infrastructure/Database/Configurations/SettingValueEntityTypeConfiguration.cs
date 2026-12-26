using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Settings;

namespace Moderato.Modules.Settings.Infrastructure.Database.Configurations;

internal sealed class SettingValueEntityTypeConfiguration : IEntityTypeConfiguration<SettingValueRow>
{
    public void Configure(EntityTypeBuilder<SettingValueRow> builder)
    {
        builder.ToTable(SettingsTables.ValuesTableName);
        builder.HasKey(v => new { v.Layer, v.Scope, v.Key }).HasName($"PK_{SettingsTables.ValuesTableName}");
        builder.Property(v => v.Layer).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
        builder.Property(v => v.Scope).HasMaxLength(128);
        builder.Property(v => v.Key).HasMaxLength(SettingDefinition.KeyMaxLength);
        builder.Property(v => v.Value).HasColumnType("nvarchar(max)");
    }
}
