namespace Moderato.Modules.Audit;

/// <summary>
/// The audit module's tables in schema <c>audit</c>, as its DbContext maps them. The app's Migrator creates them
/// (<c>Moderato.Modules.Audit.Migrations</c>: <c>AuditMigrations.MigrateUp(connectionString)</c>).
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
}
