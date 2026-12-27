namespace Moderato.Migrations;

/// <summary>
/// The frozen DDL of a module's idempotency records (<c>Moderato.Idempotency.EntityFrameworkCore</c> maps the
/// version 2 table). <c>ModuleMigrations.MigrateUp</c> runs it for <see cref="FrameworkTables.Idempotency"/>; a
/// module's migration does not.
/// </summary>
public static class IdempotencyTableScripts
{
    /// <summary>The version 1 table, with a text tenant id. Never changes: the layout from before ADR-0064,
    /// which <c>ModuleMigrations.MigrateUp</c> makes version 2.</summary>
    /// <exception cref="ArgumentException"><paramref name="schema"/> is not a plain identifier (letters, digits,
    /// underscores).</exception>
    public static string CreateV1(string schema) => Create(schema, "nvarchar(64)");

    /// <summary>The version 2 table (the tenant id is a GUID) and its index in <paramref name="schema"/> (which must
    /// exist). Never changes: a later layout ships as a new version.</summary>
    /// <exception cref="ArgumentException"><paramref name="schema"/> is not a plain identifier (letters, digits,
    /// underscores).</exception>
    public static string CreateV2(string schema) => Create(schema, "uniqueidentifier");

    private static string Create(string schema, string tenantIdType)
    {
        SchemaName.ThrowIfNotPlain(schema, nameof(schema));
        return $"""
            CREATE TABLE [{schema}].[IdempotencyRecords] (
                [Id] char(64) NOT NULL,
                [TenantId] {tenantIdType} NULL,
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
