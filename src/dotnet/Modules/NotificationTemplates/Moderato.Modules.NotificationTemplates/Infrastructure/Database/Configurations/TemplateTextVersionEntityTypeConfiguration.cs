using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Contracts;
using Moderato.Modules.NotificationTemplates.Domain;

namespace Moderato.Modules.NotificationTemplates.Infrastructure.Database.Configurations;

internal sealed class TemplateTextVersionEntityTypeConfiguration : IEntityTypeConfiguration<TemplateTextVersion>
{
    public void Configure(EntityTypeBuilder<TemplateTextVersion> builder)
    {
        builder.ToTable(NotificationTemplatesTables.TemplateTextVersionsTableName);
        builder.HasKey(v => v.Id).HasName($"PK_{NotificationTemplatesTables.TemplateTextVersionsTableName}");
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.TypeKey).HasMaxLength(TemplateTextVersion.TypeKeyMaxLength).IsUnicode(false);
        builder.Property(v => v.Channel).HasMaxLength(TemplateTextVersion.ChannelMaxLength).IsUnicode(false);
        builder.Property(v => v.Language).HasMaxLength(TemplateTextVersion.LanguageMaxLength).IsUnicode(false);
        builder.Property(v => v.Title).HasMaxLength(TemplateTextVersion.TitleMaxLength);
        builder.Property(v => v.Body).HasMaxLength(TemplateTextVersion.BodyMaxLength);
        builder.Property(v => v.ChangedBy).HasMaxLength(StringLengths.Name);
        builder.Ignore(v => v.AuditId);
        // Two admins that save at the same moment: one wins. Without a filter, else the platform is left out.
        builder.HasIndex(
                v => new { v.TypeKey, v.Channel, v.Language, v.TenantId, v.Number },
                $"UX_{NotificationTemplatesTables.TemplateTextVersionsTableName}_Number")
            .IsUnique()
            .HasFilter(null);
    }
}
