namespace Moderato.EntityFrameworkCore.Idempotency;

/// <summary>
/// The name of a module's idempotency table, as the EF Core model
/// (<see cref="IdempotencyModelBuilderExtensions.ApplyModeratoIdempotency"/>) maps it. The module's migration creates
/// it (<c>Moderato.Migrations</c>: <c>IdempotencyTableScripts.CreateV1(schema)</c>); the schema-vs-model test checks
/// both agree.
/// </summary>
public static class IdempotencyTables
{
    /// <summary>The table of idempotency records.</summary>
    public const string TableName = "IdempotencyRecords";
}
