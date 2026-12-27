using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.Audit.Infrastructure.Database.Configurations;

namespace Moderato.Modules.Audit.Infrastructure.Database;

// Not tenant-isolated: it stores host records without a tenant next to tenant records, so every search filters on the
// tenant itself.
internal sealed class AuditDbContext(
    DbContextOptions<AuditDbContext> options
) : DbContext(options)
{
    public DbSet<AuditRecordRow> Records => Set<AuditRecordRow>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(AuditTables.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyConfiguration(new AuditRecordEntityTypeConfiguration());
    }
}
