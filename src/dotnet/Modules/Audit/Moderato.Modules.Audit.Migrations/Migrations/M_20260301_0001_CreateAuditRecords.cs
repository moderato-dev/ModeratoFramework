using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.Audit.Migrations.Migrations;

/// <summary>
/// Version 1 of the audit module: its inbox and outbox (<see cref="OutboxTableScripts.CreateV1"/>) and the stored
/// records with their search indexes. The schema comes with the history table. Frozen: a later layout ships as a new
/// migration. Public only because FluentMigrator finds exported migrations.
/// </summary>
[Migration(2026_03_01_0001, "audit: records")]
public sealed class M_20260301_0001_CreateAuditRecords : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql(OutboxTableScripts.CreateV1(AuditMigrations.Schema));
        Execute.Sql("""
            CREATE TABLE [audit].[AuditRecords] (
                [Sequence] bigint IDENTITY(1, 1) NOT NULL,
                [RecordId] uniqueidentifier NOT NULL,
                [TenantId] varchar(63) NULL,
                [ScopeId] uniqueidentifier NOT NULL,
                [ParentScopeId] uniqueidentifier NULL,
                [ScopeKey] nvarchar(200) NOT NULL,
                [ScopeParameters] nvarchar(max) NOT NULL,
                [TraceId] varchar(32) NULL,
                [UserId] nvarchar(128) NULL,
                [OccurredAt] datetimeoffset NOT NULL,
                [Module] nvarchar(200) NOT NULL,
                [EntityType] nvarchar(200) NOT NULL,
                [EntityId] nvarchar(200) NOT NULL,
                [Action] varchar(16) NOT NULL,
                [EventKey] nvarchar(200) NULL,
                [Changes] nvarchar(max) NOT NULL,
                CONSTRAINT [PK_AuditRecords] PRIMARY KEY CLUSTERED ([Sequence])
            );
            CREATE UNIQUE INDEX [UX_AuditRecords_RecordId] ON [audit].[AuditRecords] ([RecordId]);
            CREATE INDEX [IX_AuditRecords_Object] ON [audit].[AuditRecords] ([TenantId], [Module], [EntityType], [EntityId], [OccurredAt] DESC, [Sequence] DESC);
            CREATE INDEX [IX_AuditRecords_User] ON [audit].[AuditRecords] ([TenantId], [UserId], [OccurredAt] DESC, [Sequence] DESC);
            CREATE INDEX [IX_AuditRecords_Scope] ON [audit].[AuditRecords] ([TenantId], [ScopeId]);
            CREATE INDEX [IX_AuditRecords_Trace] ON [audit].[AuditRecords] ([TenantId], [TraceId]) WHERE [TraceId] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_Time] ON [audit].[AuditRecords] ([TenantId], [OccurredAt] DESC, [Sequence] DESC);
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
