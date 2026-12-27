namespace Moderato.Modules.Audit.Contracts.Responses;

/// <summary>The users or units to filter the audit log on, as <c>GET /audit/users</c> and <c>GET /audit/units</c>
/// return them.</summary>
public sealed record AuditFilterOptions
{
    /// <summary>The first ones, by name.</summary>
    public required IReadOnlyList<AuditFilterOption> Items { get; init; }

    /// <summary>Whether there are more: search to find them.</summary>
    /// <example>false</example>
    public required bool HasMore { get; init; }
}

/// <summary>One user or unit.</summary>
public sealed record AuditFilterOption
{
    /// <summary>The ID, as the filter takes it.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public required string Id { get; init; }

    /// <summary>The name; of a unit after those above it.</summary>
    /// <example>North / Shop 1</example>
    public required string Name { get; init; }
}
