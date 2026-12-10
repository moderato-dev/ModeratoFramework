using System.Text.RegularExpressions;

namespace Moderato.EntityFrameworkCore.Idempotency;

/// <summary>
/// The name and the DDL of a module's idempotency table, for the module's own migration (FluentMigrator:
/// <c>Execute.Sql(IdempotencyTables.CreateScriptV1("banking"))</c>, or copy the script). The EF Core model
/// (<see cref="IdempotencyModelBuilderExtensions.ApplyModeratoIdempotency"/>) maps exactly this table.
/// </summary>
public static partial class IdempotencyTables
{
    /// <summary>The table of idempotency records.</summary>
    public const string TableName = "IdempotencyRecords";

    /// <summary>
    /// The version 1 table and its index in <paramref name="schema"/> (which must exist). Never changes: a later version ships
    /// as a separate upgrade script, so a migration that calls this keeps producing the same schema.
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
            CREATE TABLE [{schema}].[{TableName}] (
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
                CONSTRAINT [PK_{TableName}] PRIMARY KEY CLUSTERED ([Id])
            );
            CREATE INDEX [IX_{TableName}_ExpiresAt] ON [{schema}].[{TableName}] ([ExpiresAt]);
            """;
    }

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierRegex();
}
