using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;

namespace Moderato.Modules.Mail.Infrastructure.Database;

internal sealed class MailDbContext(
    DbContextOptions<MailDbContext> options
) : DbContext(options)
{
    public DbSet<FailedMailRow> FailedMails => Set<FailedMailRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(MailTables.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<FailedMailRow>(failed =>
        {
            failed.ToTable(MailTables.FailedMailsTableName);
            failed.HasKey(f => f.Id).HasName($"PK_{MailTables.FailedMailsTableName}");
            failed.Property(f => f.Id).ValueGeneratedNever();
            failed.Property(f => f.Template).HasMaxLength(190);
            failed.Property(f => f.Error).HasMaxLength(400);
            failed.Property(f => f.Payload).HasColumnType("nvarchar(max)");
            failed.HasIndex(f => f.FailedAt).HasDatabaseName($"IX_{MailTables.FailedMailsTableName}_FailedAt");
        });
    }
}
