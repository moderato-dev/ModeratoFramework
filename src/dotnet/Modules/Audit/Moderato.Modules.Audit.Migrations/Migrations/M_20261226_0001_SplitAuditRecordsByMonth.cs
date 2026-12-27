using FluentMigrator;

namespace Moderato.Modules.Audit.Migrations.Migrations;

/// <summary>
/// Splits the stored records by month (a partition per month, UTC) and lets the database refuse a change or a removal.
/// Existing records move along, in one transaction. Public only because FluentMigrator finds exported migrations.
/// </summary>
[Migration(2026_12_26_0001, "audit: records per month, append-only")]
public sealed class M_20261226_0001_SplitAuditRecordsByMonth : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        // The last period has no end: a record of a month that was never made is stored there.
        Execute.Sql("""
            DECLARE @first datetimeoffset = (SELECT MIN([OccurredAt]) FROM [audit].[AuditRecords]);
            DECLARE @now datetimeoffset = SYSUTCDATETIME();
            SET @first = SWITCHOFFSET(COALESCE(@first, @now), 0);
            IF @first > @now SET @first = @now;
            IF @first < DATEADD(year, -10, @now) SET @first = DATEADD(year, -10, @now);
            DECLARE @period datetimeoffset = DATETIMEOFFSETFROMPARTS(YEAR(@first), MONTH(@first), 1, 0, 0, 0, 0, 0, 0, 7);
            CREATE PARTITION FUNCTION [AuditRecordsPerMonth] (datetimeoffset) AS RANGE RIGHT FOR VALUES (@period);
            CREATE PARTITION SCHEME [AuditRecordsPerMonth] AS PARTITION [AuditRecordsPerMonth] ALL TO ([PRIMARY]);
            WHILE @period < @now
            BEGIN
                SET @period = DATEADD(month, 1, @period);
                ALTER PARTITION SCHEME [AuditRecordsPerMonth] NEXT USED [PRIMARY];
                ALTER PARTITION FUNCTION [AuditRecordsPerMonth]() SPLIT RANGE (@period);
            END;
            """);

        // EXECUTE AS OWNER: the app may add a period without the right to alter anything itself.
        Execute.Sql("""
            CREATE PROCEDURE [audit].[AddAuditPeriods] WITH EXECUTE AS OWNER AS
            BEGIN
                SET NOCOUNT, XACT_ABORT ON;
                SET LOCK_TIMEOUT 5000;
                BEGIN TRANSACTION;
                DECLARE @locked int;
                EXEC @locked = sp_getapplock @Resource = N'audit.AddAuditPeriods', @LockMode = 'Exclusive', @LockTimeout = 5000;
                IF @locked < 0 THROW 50001, 'Another run is adding the audit periods.', 1;
                DECLARE @now datetimeoffset = SYSUTCDATETIME();
                DECLARE @period datetimeoffset = DATETIMEOFFSETFROMPARTS(YEAR(@now), MONTH(@now), 1, 0, 0, 0, 0, 0, 0, 7);
                DECLARE @last datetimeoffset = DATEADD(month, 12, @period);
                WHILE @period < @last
                BEGIN
                    SET @period = DATEADD(month, 1, @period);
                    IF NOT EXISTS (
                        SELECT 1 FROM sys.partition_functions f
                        JOIN sys.partition_range_values v ON v.function_id = f.function_id
                        WHERE f.name = N'AuditRecordsPerMonth' AND CAST(v.value AS datetimeoffset) = @period)
                    BEGIN
                        ALTER PARTITION SCHEME [AuditRecordsPerMonth] NEXT USED [PRIMARY];
                        ALTER PARTITION FUNCTION [AuditRecordsPerMonth]() SPLIT RANGE (@period);
                    END;
                END;
                COMMIT;
            END;
            """);
        Execute.Sql("EXEC [audit].[AddAuditPeriods];");

        // Ascending keys: SQL Server reads periods and rows backwards for "newest first"; descending keys need a sort.
        Execute.Sql("""
            DROP INDEX [UX_AuditRecords_RecordId] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_Object] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_User] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_Scope] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_Trace] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_Time] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_Unit] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_ActingFor] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_Session] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_Security] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_Account] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_SystemActor] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_TriggeredBy] ON [audit].[AuditRecords];
            DROP INDEX [IX_AuditRecords_ParentScope] ON [audit].[AuditRecords];
            ALTER TABLE [audit].[AuditRecords] DROP CONSTRAINT [PK_AuditRecords];
            ALTER TABLE [audit].[AuditRecords] ADD CONSTRAINT [PK_AuditRecords]
                PRIMARY KEY CLUSTERED ([OccurredAt], [Sequence]) ON [AuditRecordsPerMonth] ([OccurredAt]);
            CREATE UNIQUE INDEX [UX_AuditRecords_RecordId] ON [audit].[AuditRecords] ([RecordId], [OccurredAt]);
            CREATE INDEX [IX_AuditRecords_Object] ON [audit].[AuditRecords] ([TenantId], [Module], [EntityType], [EntityId], [OccurredAt], [Sequence]) INCLUDE ([Category], [UnitId]);
            CREATE INDEX [IX_AuditRecords_User] ON [audit].[AuditRecords] ([TenantId], [UserId], [OccurredAt], [Sequence]) INCLUDE ([Category], [Module], [UnitId]);
            CREATE INDEX [IX_AuditRecords_Time] ON [audit].[AuditRecords] ([TenantId], [OccurredAt], [Sequence]) INCLUDE ([Category], [Module], [UnitId]);
            CREATE INDEX [IX_AuditRecords_Scope] ON [audit].[AuditRecords] ([TenantId], [ScopeId]);
            CREATE INDEX [IX_AuditRecords_ParentScope] ON [audit].[AuditRecords] ([TenantId], [ParentScopeId]) INCLUDE ([ScopeId]) WHERE [ParentScopeId] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_Trace] ON [audit].[AuditRecords] ([TenantId], [TraceId]) WHERE [TraceId] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_Session] ON [audit].[AuditRecords] ([TenantId], [SessionId]) WHERE [SessionId] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_Unit] ON [audit].[AuditRecords] ([TenantId], [UnitId], [OccurredAt], [Sequence]) INCLUDE ([Category], [Module]) WHERE [UnitId] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_ActingFor] ON [audit].[AuditRecords] ([TenantId], [ActingForUserId], [OccurredAt], [Sequence]) INCLUDE ([Category], [Module], [UnitId]) WHERE [ActingForUserId] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_SystemActor] ON [audit].[AuditRecords] ([TenantId], [SystemActor], [OccurredAt], [Sequence]) INCLUDE ([Category], [Module], [UnitId]) WHERE [SystemActor] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_TriggeredBy] ON [audit].[AuditRecords] ([TenantId], [TriggeredByUserId], [OccurredAt], [Sequence]) INCLUDE ([Category], [Module], [UnitId]) WHERE [TriggeredByUserId] IS NOT NULL;
            CREATE INDEX [IX_AuditRecords_Security] ON [audit].[AuditRecords] ([OccurredAt], [Sequence]) WHERE [Category] = 'security';
            CREATE INDEX [IX_AuditRecords_Account] ON [audit].[AuditRecords] ([EntityId], [OccurredAt], [Sequence]) INCLUDE ([EntityType]) WHERE [Category] = 'security';
            """);

        // To public: every identity, whatever its name or role; only the owner of the table is not bound by it.
        Execute.Sql("""
            DENY UPDATE, DELETE ON [audit].[AuditRecords] TO public;
            GRANT EXECUTE ON [audit].[AddAuditPeriods] TO public;
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
