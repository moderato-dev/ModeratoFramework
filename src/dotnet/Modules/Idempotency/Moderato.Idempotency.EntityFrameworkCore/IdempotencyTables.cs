namespace Moderato.Idempotency.EntityFrameworkCore;

/// <summary>The name of a module's idempotency table, as the EF Core model
/// (<see cref="IdempotencyModelBuilderExtensions.ApplyModeratoIdempotency"/>) maps it.
/// <c>ModuleMigrations.MigrateUp</c> creates it (<c>FrameworkTables.Idempotency</c>); the schema-vs-model test checks
/// both agree.</summary>
public static class IdempotencyTables
{
    /// <summary>The table of idempotency records.</summary>
    public const string TableName = "IdempotencyRecords";
}
