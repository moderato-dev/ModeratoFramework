using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.NotificationTemplates.Domain;

namespace Moderato.Modules.NotificationTemplates.Infrastructure.Database;

// Not tenant-isolated: a notification of a tenant also reads the text of the platform, and it is sent outside a
// request.
internal sealed class NotificationTemplatesDbContext(
    DbContextOptions<NotificationTemplatesDbContext> options
) : DbContext(options)
{
    public DbSet<TemplateTextVersion> Versions => Set<TemplateTextVersion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(NotificationTemplatesTables.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<TemplateTextVersion>(version =>
        {
            version.ToTable(NotificationTemplatesTables.TemplateTextVersionsTableName);
            version.HasKey(v => v.Id).HasName($"PK_{NotificationTemplatesTables.TemplateTextVersionsTableName}");
            version.Property(v => v.Id).ValueGeneratedNever();
            version.Property(v => v.TypeKey).HasMaxLength(TemplateTextVersion.TypeKeyMaxLength).IsUnicode(false);
            version.Property(v => v.Channel).HasMaxLength(TemplateTextVersion.ChannelMaxLength).IsUnicode(false);
            version.Property(v => v.Language).HasMaxLength(TemplateTextVersion.LanguageMaxLength).IsUnicode(false);
            version.Property(v => v.Title).HasMaxLength(TemplateTextVersion.TitleMaxLength);
            version.Property(v => v.Body).HasMaxLength(TemplateTextVersion.BodyMaxLength);
            version.Property(v => v.ChangedBy).HasMaxLength(StringLengths.Name);
            version.Ignore(v => v.AuditId);
            // Two admins that save at the same moment: one wins. Without a filter, else the platform is left out.
            version.HasIndex(
                    v => new { v.TypeKey, v.Channel, v.Language, v.TenantId, v.Number },
                    $"UX_{NotificationTemplatesTables.TemplateTextVersionsTableName}_Number")
                .IsUnique()
                .HasFilter(null);
        });
    }
}
