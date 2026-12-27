using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Audit.Contracts.Queries;

/// <summary>The body of <c>QUERY /audit/records</c> and the security event views: every filter is optional and they
/// combine (AND). Only the records the caller has the right for are searched, in the caller's tenant (host scope:
/// records without a tenant). Sorted newest first, stable (<c>occurredAt</c>, then store order).</summary>
public sealed record AuditRecordsQuery : PageRequest
{
    /// <summary>The module that owns the object (<c>banking</c>).</summary>
    /// <example>banking</example>
    [StringLength(100)]
    public string? Module { get; init; }

    /// <summary>The object's entity type key (<c>customer</c>).</summary>
    /// <example>customer</example>
    [StringLength(100)]
    public string? EntityType { get; init; }

    /// <summary>
    /// The object's ID as invariant text (<c>17</c>); with <see cref="EntityType"/>: one object's history.
    /// </summary>
    /// <example>17</example>
    [StringLength(200)]
    public string? EntityId { get; init; }

    /// <summary>The user who made the changes (user ID, never a name).</summary>
    /// <example>user-42</example>
    [StringLength(128)]
    public string? UserId { get; init; }

    /// <summary>What did it without a user: a job, a message handler, an integration.</summary>
    /// <example>system:job:reservations.expire-hold</example>
    [StringLength(128)]
    public string? SystemActor { get; init; }

    /// <summary>The user who started or scheduled the job, or caused the message (user ID).</summary>
    /// <example>user-42</example>
    [StringLength(128)]
    public string? TriggeredByUserId { get; init; }

    /// <summary>The calling application: the app itself or an API or MCP client ID.</summary>
    /// <example>Ticketing.Host</example>
    [StringLength(200)]
    public string? Application { get; init; }

    /// <summary>The channel: <c>web</c>, <c>api</c>, <c>mobile</c> or <c>mcp</c>.</summary>
    /// <example>web</example>
    [StringLength(32)]
    public string? Channel { get; init; }

    /// <summary>The unit the work belongs to.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public Guid? UnitId { get; init; }

    /// <summary>The user someone else, or an AI, acted for (user ID).</summary>
    /// <example>user-7</example>
    [StringLength(128)]
    public string? ActingForUserId { get; init; }

    /// <summary>The sign-in session.</summary>
    /// <example>q8Zk1vXl0R2mWc7TnB5yQA</example>
    [StringLength(128)]
    public string? SessionId { get; init; }

    /// <summary>The audit scope (business action) the records belong to.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public Guid? ScopeId { get; init; }

    /// <summary>The OpenTelemetry trace ID (32 lowercase hex characters).</summary>
    /// <example>4bf92f3577b34da6a3ce929d0e0e4736</example>
    [RegularExpression("^[0-9a-f]{32}$")]
    public string? TraceId { get; init; }

    /// <summary>Records at or after this moment.</summary>
    /// <example>2026-12-01T00:00:00+00:00</example>
    public DateTimeOffset? OccurredFrom { get; init; }

    /// <summary>Records before this moment (exclusive), so consecutive ranges never overlap.</summary>
    /// <example>2026-12-11T00:00:00+00:00</example>
    public DateTimeOffset? OccurredBefore { get; init; }

    /// <summary>The category: <c>change</c>, <c>read</c>, <c>security</c> or <c>custom</c>.</summary>
    /// <example>change</example>
    [RegularExpression("^(change|read|security|custom)$")]
    public string? Category { get; init; }

    /// <summary><c>created</c>, <c>changed</c>, <c>deleted</c>, <c>read</c> or <c>recorded</c>.</summary>
    /// <example>changed</example>
    [RegularExpression("^(created|changed|deleted|read|recorded)$")]
    public string? Action { get; init; }
}
