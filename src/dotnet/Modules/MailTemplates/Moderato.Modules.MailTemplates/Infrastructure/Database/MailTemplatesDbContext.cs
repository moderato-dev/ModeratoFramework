using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.MailTemplates.Domain;
using Moderato.Modules.MailTemplates.Infrastructure.Database.Configurations;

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
        modelBuilder.ApplyConfiguration(new MailTextVersionEntityTypeConfiguration());
    }
}
