using FluentMigrator;

namespace Moderato.Modules.Audit.Migrations.Migrations;

/// <summary>
/// Adds which system actor did it and which user triggered it. Older records keep <c>NULL</c>. Public only because
/// FluentMigrator finds exported migrations.
/// </summary>
[Migration(2026_12_24_0003, "audit: system actors and triggered by")]
public sealed class M_20261224_0003_AddAuditRecordSystemActor : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE [audit].[AuditRecords] ADD
                [SystemActor] nvarchar(128) NULL,
                [TriggeredByUserId] nvarchar(128) NULL;
            """);
        Execute.Sql("""
            CREATE INDEX [IX_AuditRecords_SystemActor] ON [audit].[AuditRecords] ([TenantId], [SystemActor], [OccurredAt] DESC, [Sequence] DESC) WHERE [SystemActor] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_TriggeredBy] ON [audit].[AuditRecords] ([TenantId], [TriggeredByUserId], [OccurredAt] DESC, [Sequence] DESC) WHERE [TriggeredByUserId] IS NOT NULL;
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
