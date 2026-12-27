namespace Moderato.Modules.Audit.Contracts.Responses;

/// <summary>What the caller may see of the audit log, as <c>GET /audit/access</c> returns it: nothing is an empty list
/// of modules, not a 403.</summary>
public sealed record AuditAccess
{
    /// <summary>The modules with records the caller may see, in at least one unit.</summary>
    /// <example>["banking"]</example>
    public required IReadOnlyList<string> Modules { get; init; }

    /// <summary>Whether <c>GET /audit/units</c> has units to filter on.</summary>
    /// <example>true</example>
    public required bool HasUnits { get; init; }

    /// <summary>Whether <c>GET /audit/users</c> finds users by name: the app knows the names, and the caller has a
    /// right for the whole tenant.</summary>
    /// <example>true</example>
    public required bool HasUserNames { get; init; }
}
