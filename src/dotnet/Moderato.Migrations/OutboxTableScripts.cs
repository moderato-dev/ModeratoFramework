namespace Moderato.Migrations;

/// <summary>
/// The frozen DDL of a module's outbox and inbox (<c>Moderato.EntityFrameworkCore.Outbox</c> maps exactly these
/// tables), for the module's migration: <c>Execute.Sql(OutboxTableScripts.CreateV1(BankingNames.Schema))</c>.
/// </summary>
public static class OutboxTableScripts
{
    /// <summary>
    /// The version 1 tables, their indexes and the HiLo sequence in <paramref name="schema"/> (which must exist). Never
    /// changes: a later layout ships as a separate upgrade script, so a migration that calls this keeps producing the
    /// same schema.
    /// </summary>
    /// <param name="schema">The module's schema (<c>banking</c>).</param>
    /// <returns>One T-SQL batch.</returns>
    /// <exception cref="ArgumentException"><paramref name="schema"/> is not a plain identifier (letters, digits,
    /// underscores).</exception>
    public static string CreateV1(string schema)
    {
        SchemaName.ThrowIfNotPlain(schema, nameof(schema));
        return $"""
            CREATE SEQUENCE [{schema}].[OutboxMessageSequence] AS bigint START WITH 1 INCREMENT BY 100;
            CREATE TABLE [{schema}].[OutboxMessages] (
                [Sequence] bigint NOT NULL,
                [MessageId] uniqueidentifier NOT NULL,
                [Type] nvarchar(200) NOT NULL,
                [Source] nvarchar(100) NOT NULL,
                [OccurredAt] datetimeoffset NOT NULL,
                [Body] varbinary(max) NOT NULL,
                [Headers] nvarchar(max) NOT NULL,
                [PartitionKey] nvarchar(200) NULL,
                [FailedAttempts] int NOT NULL,
                [LastError] nvarchar(2000) NULL,
                [RetryAt] datetimeoffset NULL,
                [LeasedUntil] datetimeoffset NULL,
                CONSTRAINT [PK_OutboxMessages] PRIMARY KEY CLUSTERED ([Sequence])
            );
            CREATE UNIQUE INDEX [IX_OutboxMessages_MessageId] ON [{schema}].[OutboxMessages] ([MessageId]);
            CREATE INDEX [IX_OutboxMessages_Pending] ON [{schema}].[OutboxMessages] ([OccurredAt], [Sequence])
                INCLUDE ([RetryAt], [LeasedUntil]) WHERE [RetryAt] IS NOT NULL;
            CREATE TABLE [{schema}].[InboxMessages] (
                [Subscription] nvarchar(300) NOT NULL,
                [MessageId] uniqueidentifier NOT NULL,
                [ProcessedAt] datetimeoffset NOT NULL,
                CONSTRAINT [PK_InboxMessages] PRIMARY KEY NONCLUSTERED ([Subscription], [MessageId])
            );
            CREATE CLUSTERED INDEX [IX_InboxMessages_ProcessedAt] ON [{schema}].[InboxMessages] ([ProcessedAt]);
            """;
    }
}
