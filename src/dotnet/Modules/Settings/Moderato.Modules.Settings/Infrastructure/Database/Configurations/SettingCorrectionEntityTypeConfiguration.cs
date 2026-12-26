using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Settings;

namespace Moderato.Modules.Settings.Infrastructure.Database.Configurations;

internal sealed class SettingCorrectionEntityTypeConfiguration : IEntityTypeConfiguration<SettingCorrectionRow>
{
    public void Configure(EntityTypeBuilder<SettingCorrectionRow> builder)
    {
        builder.ToTable(SettingsTables.CorrectionsTableName);
        builder.HasKey(c => c.Id).HasName($"PK_{SettingsTables.CorrectionsTableName}");
        builder.Property(c => c.Id).HasMaxLength(128);
        builder.Property(c => c.Key).HasMaxLength(SettingDefinition.KeyMaxLength);
        builder.Property(c => c.Correction).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
        builder.Property(c => c.Limit).HasColumnType("nvarchar(max)");
        builder.Property(c => c.RequestedBy).HasMaxLength(AuditColumns.UserIdMaxLength);
    }
}
