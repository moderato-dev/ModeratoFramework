using Moderato.EntityFrameworkCore.Outbox;

namespace Moderato.Modules.Audit;

/// <summary>
/// The audit module's tables in schema <c>audit</c>. Applications migrate them (FluentMigrator), e.g.
/// <c>Create.Schema(AuditTables.Schema); Execute.Sql(AuditTables.CreateScriptV1());</c>.
/// </summary>
public static class AuditTables
{
    /// <summary>The module's schema.</summary>
    public const string Schema = AuditModule.ModuleName;

    /// <summary>The stored records.</summary>
    public const string RecordsTableName = "AuditRecords";

    /// <summary>Longest stored module name, entity type, scope or event key.</summary>
    internal const int KeyMaxLength = 200;

    /// <summary>Longest stored entity ID.</summary>
    internal const int EntityIdMaxLength = 200;

    /// <summary>Longest stored user ID (the audit columns' <c>nvarchar(128)</c>).</summary>
    internal const int UserIdMaxLength = 128;

    /// <summary>A tenant ID (<c>TenantId.Pattern</c>: at most 63 ASCII characters).</summary>
    internal const int TenantIdMaxLength = 63;

    /// <summary>A W3C trace ID: 32 hex characters.</summary>
    internal const int TraceIdLength = 32;

    /// <summary>
    /// The DDL of version 1, for schema <see cref="Schema"/> (create the schema first): the module's inbox and outbox
    /// (<see cref="OutboxTables.CreateScriptV1"/>) and <see cref="RecordsTableName"/> with its indexes. Never changes; a later
    /// version ships as a separate script.
    /// </summary>
    /// <returns>The SQL Server statements.</returns>
    public static string CreateScriptV1() => OutboxTables.CreateScriptV1(Schema) + Environment.NewLine + $"""
        CREATE TABLE [{Schema}].[{RecordsTableName}] (
            [Sequence] bigint IDENTITY(1, 1) NOT NULL,
            [RecordId] uniqueidentifier NOT NULL,
            [TenantId] varchar({TenantIdMaxLength}) NULL,
            [ScopeId] uniqueidentifier NOT NULL,
            [ParentScopeId] uniqueidentifier NULL,
            [ScopeKey] nvarchar({KeyMaxLength}) NOT NULL,
            [ScopeParameters] nvarchar(max) NOT NULL,
            [TraceId] varchar({TraceIdLength}) NULL,
            [UserId] nvarchar({UserIdMaxLength}) NULL,
            [OccurredAt] datetimeoffset NOT NULL,
            [Module] nvarchar({KeyMaxLength}) NOT NULL,
            [EntityType] nvarchar({KeyMaxLength}) NOT NULL,
            [EntityId] nvarchar({EntityIdMaxLength}) NOT NULL,
            [Action] varchar(16) NOT NULL,
            [EventKey] nvarchar({KeyMaxLength}) NULL,
            [Changes] nvarchar(max) NOT NULL,
            CONSTRAINT [PK_{RecordsTableName}] PRIMARY KEY CLUSTERED ([Sequence])
        );
        CREATE UNIQUE INDEX [UX_{RecordsTableName}_RecordId] ON [{Schema}].[{RecordsTableName}] ([RecordId]);
        CREATE INDEX [IX_{RecordsTableName}_Object] ON [{Schema}].[{RecordsTableName}] ([TenantId], [Module], [EntityType], [EntityId], [OccurredAt] DESC, [Sequence] DESC);
        CREATE INDEX [IX_{RecordsTableName}_User] ON [{Schema}].[{RecordsTableName}] ([TenantId], [UserId], [OccurredAt] DESC, [Sequence] DESC);
        CREATE INDEX [IX_{RecordsTableName}_Scope] ON [{Schema}].[{RecordsTableName}] ([TenantId], [ScopeId]);
        CREATE INDEX [IX_{RecordsTableName}_Trace] ON [{Schema}].[{RecordsTableName}] ([TenantId], [TraceId]) WHERE [TraceId] IS NOT NULL;
        CREATE INDEX [IX_{RecordsTableName}_Time] ON [{Schema}].[{RecordsTableName}] ([TenantId], [OccurredAt] DESC, [Sequence] DESC);
        """;
}
