using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Settings;

namespace Moderato.Modules.Settings.Infrastructure.Database.Configurations;

internal sealed class SettingLimitEntityTypeConfiguration : IEntityTypeConfiguration<SettingLimitRow>
{
    public void Configure(EntityTypeBuilder<SettingLimitRow> builder)
    {
        builder.ToTable(SettingsTables.LimitsTableName);
        builder.HasKey(l => new { l.Layer, l.Scope, l.Key }).HasName($"PK_{SettingsTables.LimitsTableName}");
        builder.Property(l => l.Layer).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
        builder.Property(l => l.Scope).HasMaxLength(128);
        builder.Property(l => l.Key).HasMaxLength(SettingDefinition.KeyMaxLength);
        builder.Property(l => l.Limit).HasColumnType("nvarchar(max)");
    }
}
