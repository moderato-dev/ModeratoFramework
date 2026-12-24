namespace Moderato.Auditing.Primitives;

/// <summary>
/// One audited fact about one entity, a child of an audit scope. Written to the module's outbox in the same transaction
/// as the change (<c>IAuditRecordSink</c> in <c>Moderato.Auditing</c>), relayed to the audit module, idempotent on
/// <see cref="Id"/>. Who = user ID only; everything is keys and typed values, never translated text.
/// </summary>
public sealed record AuditRecord
{
    private readonly AuditCategory? _category;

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

    /// <summary>The category of the scope; default <see cref="AuditCategory.Read"/> for a read, else
    /// <see cref="AuditCategory.Change"/>.</summary>
    public AuditCategory Category
    {
        get => _category ?? (Action == AuditAction.Read ? AuditCategory.Read : AuditCategory.Change);
        init => _category = value;
    }

    /// <summary>The OpenTelemetry trace ID.</summary>
    public string? TraceId { get; init; }

    /// <summary>The user ID; <see langword="null"/> for system work (<see cref="SystemActor"/>) and anonymous.
    /// Never a name.</summary>
    public string? UserId { get; init; }

    /// <summary>What did it without a user: <c>system:job:reservations.expire-hold</c>, <c>integration:github</c>;
    /// <see langword="null"/> for a user.</summary>
    public string? SystemActor { get; init; }

    /// <summary>The user behind <see cref="SystemActor"/>: who started or scheduled the job, or caused the
    /// message.</summary>
    public string? TriggeredByUserId { get; init; }

    /// <summary>The tenant ID; <see langword="null"/> in host scope or without multi-tenancy.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>The calling application: the app itself or the client ID of an API or MCP client.</summary>
    public string? Application { get; init; }

    /// <summary>The channel: <c>web</c>, <c>api</c>, <c>mobile</c> or <c>mcp</c>; <see langword="null"/> for system
    /// work.</summary>
    public string? Channel { get; init; }

    /// <summary>The ID of the unit the work belongs to; <see langword="null"/> without units.</summary>
    public Guid? UnitId { get; init; }

    /// <summary>The ID of the user <see cref="UserId"/> acted for (AI, impersonation).</summary>
    public string? ActingForUserId { get; init; }

    /// <summary>The ID of the sign-in session, which keeps the IP address and the device.</summary>
    public string? SessionId { get; init; }

    /// <summary>When it happened (<see cref="TimeProvider"/>).</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>The module that owns the entity (<c>banking</c>).</summary>
    public required string ModuleName { get; init; }

    /// <summary>The entity type key (<c>account</c>); <see langword="null"/> for an event that is not about one
    /// entity.</summary>
    public required string? EntityType { get; init; }

    /// <summary>The entity ID, as text.</summary>
    public required string? EntityId { get; init; }

    /// <summary>What happened.</summary>
    public required AuditAction Action { get; init; }

    /// <summary>The meaning from the domain event, as a key (<c>audit.events.account-opened</c>), if any.</summary>
    public string? EventKey { get; init; }

    /// <summary>The field changes; empty below <see cref="AuditLevel.Full"/>.</summary>
    public IReadOnlyList<AuditFieldChange> Changes { get; init; } = [];

    /// <summary>App-specific data the framework has no field for (<c>aiModel</c>), from
    /// <c>IAuditScope.Extend</c>.</summary>
    public IReadOnlyDictionary<string, AuditValue> Extensions { get; init; } =
        new Dictionary<string, AuditValue>();
}
