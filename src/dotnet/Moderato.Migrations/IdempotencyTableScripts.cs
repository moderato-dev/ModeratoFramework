namespace Moderato.Migrations;

/// <summary>
/// The frozen DDL of a module's idempotency records (<c>Moderato.EntityFrameworkCore.Idempotency</c> maps exactly this
/// table), for the module's migration: <c>Execute.Sql(IdempotencyTableScripts.CreateV1(BankingNames.Schema))</c>.
/// </summary>
public static class IdempotencyTableScripts
{
    /// <summary>
    /// The version 1 table and its index in <paramref name="schema"/> (which must exist). Never changes: a later layout
    /// ships as a separate upgrade script, so a migration that calls this keeps producing the same schema.
    /// </summary>
    /// <param name="schema">The module's schema (<c>banking</c>).</param>
    /// <returns>One T-SQL batch.</returns>
    /// <exception cref="ArgumentException"><paramref name="schema"/> is not a plain identifier (letters, digits,
    /// underscores).</exception>
    public static string CreateV1(string schema)
    {
        SchemaName.ThrowIfNotPlain(schema, nameof(schema));
        return $"""
            CREATE TABLE [{schema}].[IdempotencyRecords] (
                [Id] char(64) NOT NULL,
                [TenantId] nvarchar(64) NULL,
                [UserId] nvarchar(256) NULL,
                [Endpoint] nvarchar(450) NOT NULL,
                [IdempotencyKey] nvarchar(255) NOT NULL,
                [RequestHash] varchar(64) NOT NULL,
                [ExpiresAt] datetimeoffset NOT NULL,
                [StatusCode] int NULL,
                [ResponseHeaders] nvarchar(max) NULL,
                [ResponseBody] varbinary(max) NULL,
                CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY CLUSTERED ([Id])
            );
            CREATE INDEX [IX_IdempotencyRecords_ExpiresAt] ON [{schema}].[IdempotencyRecords] ([ExpiresAt]);
            """;
    }
}
