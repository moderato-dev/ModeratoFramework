namespace Moderato.Auditing.Primitives;

/// <summary>
/// One audited fact about one entity, a child of an audit scope. Written to the module's outbox in the same transaction
/// as the change (<c>IAuditRecordSink</c> in <c>Moderato.Auditing</c>), relayed to the audit module, idempotent on
/// <see cref="Id"/>. Who = user ID only; everything is keys and typed values, never translated text.
/// </summary>
public sealed record AuditRecord
{
    /// <summary>The record ID: the relay's idempotency key.</summary>
    public required Guid Id { get; init; }

    /// <summary>The scope the fact belongs to.</summary>
    public required AuditScopeId ScopeId { get; init; }

    /// <summary>The parent of that scope, if any.</summary>
    public AuditScopeId? ParentScopeId { get; init; }

    /// <summary>The business action key of the scope.</summary>
    public required string ScopeKey { get; init; }

    /// <summary>The typed parameters of the scope key.</summary>
    public IReadOnlyDictionary<string, AuditValue> ScopeParameters { get; init; } =
        new Dictionary<string, AuditValue>();

    /// <summary>The OpenTelemetry trace ID.</summary>
    public string? TraceId { get; init; }

    /// <summary>The user ID; <see langword="null"/> for system work. Never a name.</summary>
    public string? UserId { get; init; }

    /// <summary>The tenant ID; <see langword="null"/> in host scope or without multi-tenancy.</summary>
    public string? TenantId { get; init; }

    /// <summary>When it happened (<see cref="TimeProvider"/>).</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>The module that owns the entity (<c>banking</c>).</summary>
    public required string ModuleName { get; init; }

    /// <summary>The entity type key (<c>account</c>).</summary>
    public required string EntityType { get; init; }

    /// <summary>The entity ID, as text.</summary>
    public required string EntityId { get; init; }

    /// <summary>What happened.</summary>
    public required AuditAction Action { get; init; }

    /// <summary>The meaning from the domain event, as a key (<c>audit.events.account-opened</c>), if any.</summary>
    public string? EventKey { get; init; }

    /// <summary>The field changes; empty below <see cref="AuditLevel.Full"/>.</summary>
    public IReadOnlyList<AuditFieldChange> Changes { get; init; } = [];
}
