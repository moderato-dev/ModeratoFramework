using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.MailTemplates.Domain;

namespace Moderato.Modules.MailTemplates.Infrastructure.Database;

// Not tenant-isolated: a mail of a tenant also reads the text of the platform, and it is sent outside a request.
internal sealed class MailTemplatesDbContext(
    DbContextOptions<MailTemplatesDbContext> options
) : DbContext(options)
{
    public DbSet<MailTextVersion> Versions => Set<MailTextVersion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(MailTemplatesTables.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<MailTextVersion>(version =>
        {
            version.ToTable(MailTemplatesTables.MailTextVersionsTableName);
            version.HasKey(v => v.Id).HasName($"PK_{MailTemplatesTables.MailTextVersionsTableName}");
            version.Property(v => v.Id).ValueGeneratedNever();
            version.Property(v => v.MailType).HasMaxLength(MailTextVersion.MailTypeMaxLength).IsUnicode(false);
            version.Property(v => v.Language).HasMaxLength(MailTextVersion.LanguageMaxLength).IsUnicode(false);
            version.Property(v => v.Subject).HasMaxLength(MailTextVersion.SubjectMaxLength);
            version.Property(v => v.Body).HasColumnType("nvarchar(max)");
            version.Property(v => v.ChangedBy).HasMaxLength(StringLengths.Name);
            version.Ignore(v => v.AuditId);
            // Two admins that save at the same moment: one wins. Without a filter, else the platform is left out.
            version.HasIndex(
                    v => new { v.MailType, v.Language, v.TenantId, v.Number },
                    $"UX_{MailTemplatesTables.MailTextVersionsTableName}_Number")
                .IsUnique()
                .HasFilter(null);
        });
    }
}
