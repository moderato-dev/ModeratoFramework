using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Modules.Audit.Domain;

namespace Moderato.Modules.Audit.Infrastructure;

/// <summary>
/// The audit module's own DbContext: schema <c>audit</c>, its records and its inbox. Not tenant-isolated by
/// <c>Moderato.EntityFrameworkCore.MultiTenancy</c>: it stores host-scope records (no tenant) next to tenant records,
/// so the tenant is a nullable column and every search filters on it explicitly (<see cref="AuditRecordReadStore"/>).
/// </summary>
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
        modelBuilder.Entity<AuditRecordRow>(record =>
        {
            record.ToTable(AuditTables.RecordsTableName);
            record.HasKey(r => r.Sequence).HasName($"PK_{AuditTables.RecordsTableName}");
            record.HasIndex(r => r.RecordId, $"UX_{AuditTables.RecordsTableName}_RecordId").IsUnique();
            record.Property(r => r.TenantId).HasMaxLength(AuditRecordConstants.TenantIdMaxLength).IsUnicode(false);
            record.Property(r => r.ScopeKey).HasMaxLength(AuditRecordConstants.KeyMaxLength);
            record.Property(r => r.ScopeParameters).HasColumnType("nvarchar(max)");
            record.Property(r => r.TraceId).HasMaxLength(AuditRecordConstants.TraceIdLength).IsUnicode(false);
            record.Property(r => r.UserId).HasMaxLength(AuditRecordConstants.UserIdMaxLength);
            record.Property(r => r.Module).HasMaxLength(AuditRecordConstants.KeyMaxLength);
            record.Property(r => r.EntityType).HasMaxLength(AuditRecordConstants.KeyMaxLength);
            record.Property(r => r.EntityId).HasMaxLength(AuditRecordConstants.EntityIdMaxLength);
            record.Property(r => r.Action).HasMaxLength(16).IsUnicode(false);
            record.Property(r => r.EventKey).HasMaxLength(AuditRecordConstants.KeyMaxLength);
            record.Property(r => r.Changes).HasColumnType("nvarchar(max)");
        });
    }
}
