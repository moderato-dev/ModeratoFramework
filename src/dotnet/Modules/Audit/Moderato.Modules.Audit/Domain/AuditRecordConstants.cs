namespace Moderato.Modules.Audit.Domain;

internal static class AuditRecordConstants
{
    /// <summary>Longest stored module name, entity type, scope or event key.</summary>
    public const int KeyMaxLength = 200;

    /// <summary>Longest stored entity ID.</summary>
    public const int EntityIdMaxLength = 200;

    /// <summary>Longest stored user ID (the audit columns' <c>nvarchar(128)</c>).</summary>
    public const int UserIdMaxLength = 128;

    /// <summary>A tenant ID (<c>TenantId.Pattern</c>: at most 63 ASCII characters).</summary>
    public const int TenantIdMaxLength = 63;

    /// <summary>A W3C trace ID: 32 hex characters.</summary>
    public const int TraceIdLength = 32;
}
