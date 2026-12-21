namespace Moderato.Modules.Audit.Contracts;

/// <summary>
/// The audit module's permissions (permission = policy name; grant them as <c>permission</c> claims).
/// </summary>
public static class AuditPermissions
{
    /// <summary>Search the audit records of the caller's tenant (<c>QUERY /audit/records</c>).</summary>
    public const string RecordsRead = "audit.records.read";

    /// <summary>Every permission of the module.</summary>
    public static IReadOnlyList<string> All { get; } = [RecordsRead];
}
