using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;

namespace Moderato.Modules.Platform.Infrastructure.Database;

// No data of its own: the outbox carries the audit records of viewing, replaying and discarding.
internal sealed class PlatformDbContext(
    DbContextOptions<PlatformDbContext> options
) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(PlatformTables.Schema);
        modelBuilder.ApplyModeratoOutbox();
    }
}
