using Moderato.Auditing.Primitives;

namespace Moderato.Modules.Audit.Contracts.Responses;

/// <summary>
/// One stored audit record, as <c>QUERY /audit/records</c> returns it: keys and typed values (translated by the
/// client). Names of users and units are looked up when it is read, never stored.
/// </summary>
public sealed record AuditRecordItem
{
    /// <summary>The record ID (unique; the idempotency key of the delivery).</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47</example>
    public required Guid RecordId { get; init; }

    /// <summary>The audit scope (business action) the change belongs to.</summary>
    /// <example>0193a6f2-7c40-7a11-8c3e-1d2f4b6a8e90</example>
    public required Guid ScopeId { get; init; }

    /// <summary>The parent of that scope, if any.</summary>
    /// <example>null</example>
    public Guid? ParentScopeId { get; init; }

    /// <summary>The scope's key; <c>audit.unscoped</c> for changes outside a scope.</summary>
    /// <example>audit.customers.registered</example>
    public required string ScopeKey { get; init; }

    /// <summary>The category: <c>change</c>, <c>read</c>, <c>security</c> or <c>custom</c>.</summary>
    /// <example>change</example>
    public required string Category { get; init; }

    /// <summary>The scope's typed parameters.</summary>
    public required IReadOnlyDictionary<string, AuditWireValue> ScopeParameters { get; init; }

    /// <summary>The OpenTelemetry trace ID, if any.</summary>
    /// <example>4bf92f3577b34da6a3ce929d0e0e4736</example>
    public string? TraceId { get; init; }

    /// <summary>The user ID; <see langword="null"/> for system work and an anonymous caller.</summary>
    /// <example>user-42</example>
    public string? UserId { get; init; }

    /// <summary>The name of that user, if the app knows it.</summary>
    /// <example>Jos Peeters</example>
    public string? UserName { get; init; }

    /// <summary>What did it without a user: a job, a message handler, an integration; <see langword="null"/> for a
    /// user.</summary>
    /// <example>null</example>
    public string? SystemActor { get; init; }

    /// <summary>The ID of the user behind the system actor: who started or scheduled the job, or caused the message, if
    /// any.</summary>
    /// <example>null</example>
    public string? TriggeredByUserId { get; init; }

    /// <summary>The name of that user, if the app knows it.</summary>
    /// <example>null</example>
    public string? TriggeredByUserName { get; init; }

    /// <summary>The tenant ID; <see langword="null"/> without a tenant.</summary>
    /// <example>0193f000-0000-7000-8000-00000000000a</example>
    public Guid? TenantId { get; init; }

    /// <summary>The calling application: the app itself or an API or MCP client ID; <see langword="null"/> on records
    /// from before this column.</summary>
    /// <example>Ticketing.Host</example>
    public string? Application { get; init; }

    /// <summary>The channel: <c>web</c>, <c>api</c>, <c>mobile</c> or <c>mcp</c>; <see langword="null"/> for system
    /// work.</summary>
    /// <example>web</example>
    public string? Channel { get; init; }

    /// <summary>The ID of the unit the work belongs to, if any.</summary>
    /// <example>null</example>
    public Guid? UnitId { get; init; }

    /// <summary>The name of that unit after those above it, if it still exists.</summary>
    /// <example>North / Shop 1</example>
    public string? UnitName { get; init; }

    /// <summary>The ID of the user <see cref="UserId"/> acted for (AI, impersonation), if any.</summary>
    /// <example>null</example>
    public string? ActingForUserId { get; init; }

    /// <summary>The name of that user, if the app knows it.</summary>
    /// <example>null</example>
    public string? ActingForUserName { get; init; }

    /// <summary>The ID of the sign-in session, if any; the session keeps the IP address and the device.</summary>
    /// <example>null</example>
    public string? SessionId { get; init; }

    /// <summary>When the change was saved.</summary>
    /// <example>2026-12-10T09:00:00+00:00</example>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>The module that owns the entity.</summary>
    /// <example>banking</example>
    public required string Module { get; init; }

    /// <summary>The entity type key; <see langword="null"/> for an event that is not about one entity.</summary>
    /// <example>customer</example>
    public string? EntityType { get; init; }

    /// <summary>The entity ID as invariant text.</summary>
    /// <example>17</example>
    public string? EntityId { get; init; }

    /// <summary><c>created</c>, <c>changed</c>, <c>deleted</c>, <c>read</c> or <c>recorded</c>.</summary>
    /// <example>created</example>
    public required string Action { get; init; }

    /// <summary>The domain event's meaning as a key, if any.</summary>
    /// <example>null</example>
    public string? EventKey { get; init; }

    /// <summary>The field changes (keys, typed old and new values); empty below level <c>Full</c>.</summary>
    public required IReadOnlyList<AuditWireFieldChange> Changes { get; init; }

    /// <summary>App-specific data (the model of an AI call); empty when the app adds none.</summary>
    public required IReadOnlyDictionary<string, AuditWireValue> Extensions { get; init; }
}
