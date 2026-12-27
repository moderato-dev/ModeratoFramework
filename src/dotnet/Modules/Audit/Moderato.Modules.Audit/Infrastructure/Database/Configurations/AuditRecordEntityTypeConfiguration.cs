using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Moderato.Modules.Audit.Domain;

namespace Moderato.Modules.Audit.Infrastructure.Database.Configurations;

internal sealed class AuditRecordEntityTypeConfiguration : IEntityTypeConfiguration<AuditRecordRow>
{
    public void Configure(EntityTypeBuilder<AuditRecordRow> builder)
    {
        builder.ToTable(AuditTables.RecordsTableName);
        builder.HasKey(r => new { r.OccurredAt, r.Sequence }).HasName($"PK_{AuditTables.RecordsTableName}");
        builder.Property(r => r.Sequence).UseIdentityColumn();
        // Split by month on OccurredAt: a unique index of a split table holds that column.
        builder.HasIndex(r => new { r.RecordId, r.OccurredAt }, $"UX_{AuditTables.RecordsTableName}_RecordId")
            .IsUnique();
        builder.Property(r => r.ScopeKey).HasMaxLength(AuditRecordConstants.KeyMaxLength);
        builder.Property(r => r.Category).HasMaxLength(AuditRecordConstants.CategoryMaxLength).IsUnicode(false);
        builder.Property(r => r.ScopeParameters).HasColumnType("nvarchar(max)");
        builder.Property(r => r.TraceId).HasMaxLength(AuditRecordConstants.TraceIdLength).IsUnicode(false);
        builder.Property(r => r.UserId).HasMaxLength(AuditRecordConstants.UserIdMaxLength);
        builder.Property(r => r.SystemActor).HasMaxLength(AuditRecordConstants.UserIdMaxLength);
        builder.Property(r => r.TriggeredByUserId).HasMaxLength(AuditRecordConstants.UserIdMaxLength);
        builder.Property(r => r.Application).HasMaxLength(AuditRecordConstants.ApplicationMaxLength);
        builder.Property(r => r.Channel).HasMaxLength(AuditRecordConstants.ChannelMaxLength).IsUnicode(false);
        builder.Property(r => r.ActingForUserId).HasMaxLength(AuditRecordConstants.UserIdMaxLength);
        builder.Property(r => r.SessionId).HasMaxLength(AuditRecordConstants.SessionIdMaxLength);
        builder.Property(r => r.Module).HasMaxLength(AuditRecordConstants.KeyMaxLength);
        builder.Property(r => r.EntityType).HasMaxLength(AuditRecordConstants.KeyMaxLength);
        builder.Property(r => r.EntityId).HasMaxLength(AuditRecordConstants.EntityIdMaxLength);
        builder.Property(r => r.Action).HasMaxLength(16).IsUnicode(false);
        builder.Property(r => r.EventKey).HasMaxLength(AuditRecordConstants.KeyMaxLength);
        builder.Property(r => r.Changes).HasColumnType("nvarchar(max)");
        builder.Property(r => r.Extensions).HasColumnType("nvarchar(max)");
    }
}
