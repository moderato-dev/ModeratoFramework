namespace Moderato.Modules.Audit.Infrastructure.Database;

/// <summary>
/// The audit module's tables in schema <c>audit</c>, as its DbContext maps them. The app's Migrator creates them
/// (<c>Moderato.Modules.Audit.Migrations</c>: <c>AuditMigrations.MigrateUp(connectionString)</c>).
/// </summary>
public static class AuditTables
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "audit";

    /// <summary>The stored records.</summary>
    public const string RecordsTableName = "AuditRecords";
}
