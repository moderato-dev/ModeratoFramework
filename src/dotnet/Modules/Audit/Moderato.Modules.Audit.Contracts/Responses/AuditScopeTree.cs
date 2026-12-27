namespace Moderato.Modules.Audit.Contracts.Responses;

/// <summary>Everything that followed from one business action, as <c>GET /audit/scopes/{scopeId}/tree</c> returns it:
/// its child scopes, and the events and jobs after it. The client nests the records on <c>parentScopeId</c>.</summary>
public sealed record AuditScopeTree
{
    /// <summary>The highest scope found above the asked one. It can have no record of its own.</summary>
    /// <example>0193a6f2-7c40-7a11-8c3e-1d2f4b6a8e90</example>
    public required Guid RootScopeId { get; init; }

    /// <summary>The records the caller may see, oldest first.</summary>
    public required IReadOnlyList<AuditRecordItem> Records { get; init; }

    /// <summary>Whether the tree is larger than what is returned.</summary>
    /// <example>false</example>
    public required bool IsTruncated { get; init; }
}
