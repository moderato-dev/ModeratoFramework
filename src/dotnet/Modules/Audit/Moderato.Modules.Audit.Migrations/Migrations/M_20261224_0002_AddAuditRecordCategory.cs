using FluentMigrator;

namespace Moderato.Modules.Audit.Migrations.Migrations;

/// <summary>
/// Adds the category (existing records: a read or a change) and allows events that are not about one entity. Public
/// only because FluentMigrator finds exported migrations.
/// </summary>
[Migration(2026_12_24_0002, "audit: categories and security events")]
public sealed class M_20261224_0002_AddAuditRecordCategory : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE [audit].[AuditRecords] ADD [Category] varchar(16) NOT NULL
                CONSTRAINT [DF_AuditRecords_Category] DEFAULT 'change';
            ALTER TABLE [audit].[AuditRecords] ALTER COLUMN [EntityType] nvarchar(200) NULL;
            ALTER TABLE [audit].[AuditRecords] ALTER COLUMN [EntityId] nvarchar(200) NULL;
            """);
        Execute.Sql("""
            ALTER TABLE [audit].[AuditRecords] DROP CONSTRAINT [DF_AuditRecords_Category];
            UPDATE [audit].[AuditRecords] SET [Category] = 'read' WHERE [Action] = 'read';
            CREATE INDEX [IX_AuditRecords_Security] ON [audit].[AuditRecords] ([OccurredAt] DESC, [Sequence] DESC) WHERE [Category] = 'security';
            CREATE INDEX [IX_AuditRecords_Account] ON [audit].[AuditRecords] ([EntityId], [OccurredAt] DESC, [Sequence] DESC) WHERE [Category] = 'security';
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
