using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;

namespace Moderato.Modules.Audit;

/// <summary>
/// One stored audit record: the wire record, with the scope parameters and field changes as JSON (wire form).
/// </summary>
internal sealed class AuditRecordRow
{
    public long Sequence { get; set; }

    public Guid RecordId { get; set; }

    public string? TenantId { get; set; }

    public Guid ScopeId { get; set; }

    public Guid? ParentScopeId { get; set; }

    public required string ScopeKey { get; set; }

    public required string ScopeParameters { get; set; }

    public string? TraceId { get; set; }

    public string? UserId { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public required string Module { get; set; }

    public required string EntityType { get; set; }

    public required string EntityId { get; set; }

    public required string Action { get; set; }

    public string? EventKey { get; set; }

    public required string Changes { get; set; }
}

/// <summary>
/// The audit module's own DbContext: schema <c>audit</c>, its records and its inbox. Not tenant-isolated by
/// <c>Moderato.EntityFrameworkCore.MultiTenancy</c>: it stores host-scope records (no tenant) next to tenant records,
/// so the tenant is a nullable column and every search filters on it explicitly (<see cref="AuditRecordSearch"/>).
/// </summary>
internal sealed class AuditDbContext(
    DbContextOptions<AuditDbContext> options
) : DbContext(options)
{
    public DbSet<AuditRecordRow> Records => Set<AuditRecordRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(AuditTables.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<AuditRecordRow>(record =>
        {
            record.ToTable(AuditTables.RecordsTableName);
            record.HasKey(r => r.Sequence).HasName($"PK_{AuditTables.RecordsTableName}");
            record.HasIndex(r => r.RecordId, $"UX_{AuditTables.RecordsTableName}_RecordId").IsUnique();
            record.Property(r => r.TenantId).HasMaxLength(AuditTables.TenantIdMaxLength).IsUnicode(false);
            record.Property(r => r.ScopeKey).HasMaxLength(AuditTables.KeyMaxLength);
            record.Property(r => r.TraceId).HasMaxLength(AuditTables.TraceIdLength).IsUnicode(false);
            record.Property(r => r.UserId).HasMaxLength(AuditTables.UserIdMaxLength);
            record.Property(r => r.Module).HasMaxLength(AuditTables.KeyMaxLength);
            record.Property(r => r.EntityType).HasMaxLength(AuditTables.KeyMaxLength);
            record.Property(r => r.EntityId).HasMaxLength(AuditTables.EntityIdMaxLength);
            record.Property(r => r.Action).HasMaxLength(16).IsUnicode(false);
            record.Property(r => r.EventKey).HasMaxLength(AuditTables.KeyMaxLength);
        });
    }
}
