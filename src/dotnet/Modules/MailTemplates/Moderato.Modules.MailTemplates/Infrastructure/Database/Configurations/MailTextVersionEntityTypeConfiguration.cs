using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Contracts;
using Moderato.Modules.MailTemplates.Domain;

namespace Moderato.Modules.MailTemplates.Infrastructure.Database.Configurations;

internal sealed class MailTextVersionEntityTypeConfiguration : IEntityTypeConfiguration<MailTextVersion>
{
    public void Configure(EntityTypeBuilder<MailTextVersion> builder)
    {
        builder.ToTable(MailTemplatesTables.MailTextVersionsTableName);
        builder.HasKey(v => v.Id).HasName($"PK_{MailTemplatesTables.MailTextVersionsTableName}");
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.MailType).HasMaxLength(MailTextVersion.MailTypeMaxLength).IsUnicode(false);
        builder.Property(v => v.Language).HasMaxLength(MailTextVersion.LanguageMaxLength).IsUnicode(false);
        builder.Property(v => v.Subject).HasMaxLength(MailTextVersion.SubjectMaxLength);
        builder.Property(v => v.Body).HasColumnType("nvarchar(max)");
        builder.Property(v => v.ChangedBy).HasMaxLength(StringLengths.Name);
        builder.Ignore(v => v.AuditId);
        // Two admins that save at the same moment: one wins. Without a filter, else the platform is left out.
        builder.HasIndex(
                v => new { v.MailType, v.Language, v.TenantId, v.Number },
                $"UX_{MailTemplatesTables.MailTextVersionsTableName}_Number")
            .IsUnique()
            .HasFilter(null);
    }
}
