using System.Text.RegularExpressions;

namespace Moderato.EntityFrameworkCore.Outbox;

/// <summary>
/// The names and the DDL of a module's outbox and inbox tables, for the module's own migration (FluentMigrator:
/// <c>Execute.Sql(OutboxTables.CreateScriptV1("banking"))</c>, or copy the script). The EF Core model
/// (<see cref="OutboxModelBuilderExtensions.ApplyModeratoOutbox"/>) maps exactly these tables.
/// </summary>
public static partial class OutboxTables
{
    /// <summary>The outbox table.</summary>
    public const string OutboxTableName = "OutboxMessages";

    /// <summary>The inbox table.</summary>
    public const string InboxTableName = "InboxMessages";

    /// <summary>The HiLo sequence that numbers outbox messages in append order.</summary>
    public const string SequenceName = "OutboxMessageSequence";

    /// <summary>Values the sequence hands out per round trip (its increment).</summary>
    public const int SequenceBlockSize = 100;

    /// <summary>
    /// The version 1 tables, their indexes and the sequence in <paramref name="schema"/> (which must exist). Never changes:
    /// a later version ships as a separate upgrade script, so a migration that calls this keeps producing the same schema.
    /// </summary>
    /// <param name="schema">The module's schema (<c>banking</c>).</param>
    /// <returns>One T-SQL batch.</returns>
    /// <exception cref="ArgumentException"><paramref name="schema"/> is not a plain identifier (letters, digits, underscores).</exception>
    public static string CreateScriptV1(string schema)
    {
        if (schema is null || !IdentifierRegex().IsMatch(schema))
        {
            throw new ArgumentException($"'{schema}' is not a plain schema name (letters, digits, underscores; not starting with a digit).", nameof(schema));
        }

        return $"""
            CREATE SEQUENCE [{schema}].[{SequenceName}] AS bigint START WITH 1 INCREMENT BY {SequenceBlockSize};
            CREATE TABLE [{schema}].[{OutboxTableName}] (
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
                CONSTRAINT [PK_{OutboxTableName}] PRIMARY KEY CLUSTERED ([Sequence])
            );
            CREATE UNIQUE INDEX [IX_{OutboxTableName}_MessageId] ON [{schema}].[{OutboxTableName}] ([MessageId]);
            CREATE INDEX [IX_{OutboxTableName}_Pending] ON [{schema}].[{OutboxTableName}] ([OccurredAt], [Sequence])
                INCLUDE ([RetryAt], [LeasedUntil]) WHERE [RetryAt] IS NOT NULL;
            CREATE TABLE [{schema}].[{InboxTableName}] (
                [Subscription] nvarchar(300) NOT NULL,
                [MessageId] uniqueidentifier NOT NULL,
                [ProcessedAt] datetimeoffset NOT NULL,
                CONSTRAINT [PK_{InboxTableName}] PRIMARY KEY NONCLUSTERED ([Subscription], [MessageId])
            );
            CREATE CLUSTERED INDEX [IX_{InboxTableName}_ProcessedAt] ON [{schema}].[{InboxTableName}] ([ProcessedAt]);
            """;
    }

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierRegex();
}
