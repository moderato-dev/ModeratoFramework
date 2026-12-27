using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.Mail.Infrastructure.Database.Configurations;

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
        modelBuilder.ApplyConfiguration(new FailedMailEntityTypeConfiguration());
    }
}
