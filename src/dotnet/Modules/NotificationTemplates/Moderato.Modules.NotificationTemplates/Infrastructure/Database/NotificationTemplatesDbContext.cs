using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Modules.NotificationTemplates.Infrastructure.Database.Configurations;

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
        modelBuilder.ApplyConfiguration(new TemplateTextVersionEntityTypeConfiguration());
    }
}
