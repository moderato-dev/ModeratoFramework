using FluentMigrator;

namespace Moderato.Modules.Audit.Migrations.Migrations;

/// <summary>
/// Adds where a record comes from (application, channel, unit, acting-for user, session) and the app's own data.
/// Records from before keep <c>NULL</c>. Public only because FluentMigrator finds exported migrations.
/// </summary>
[Migration(2026_12_24_0001, "audit: origin and extensions")]
public sealed class M_20261224_0001_AddAuditRecordOrigin : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE [audit].[AuditRecords] ADD
                [Application] nvarchar(200) NULL,
                [Channel] varchar(32) NULL,
                [UnitId] uniqueidentifier NULL,
                [ActingForUserId] nvarchar(128) NULL,
                [SessionId] nvarchar(128) NULL,
                [Extensions] nvarchar(max) NULL;
            """);
        Execute.Sql("""
            CREATE INDEX [IX_AuditRecords_Unit] ON [audit].[AuditRecords] ([TenantId], [UnitId], [OccurredAt] DESC, [Sequence] DESC) WHERE [UnitId] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_ActingFor] ON [audit].[AuditRecords] ([TenantId], [ActingForUserId], [OccurredAt] DESC, [Sequence] DESC) WHERE [ActingForUserId] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_Session] ON [audit].[AuditRecords] ([TenantId], [SessionId]) WHERE [SessionId] IS NOT NULL;
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
