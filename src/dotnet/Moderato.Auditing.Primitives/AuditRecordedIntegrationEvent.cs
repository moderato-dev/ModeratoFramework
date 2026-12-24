using Moderato.Contracts;

namespace Moderato.Auditing.Primitives;

/// <summary>One <see cref="AuditRecord"/> on its way from a module's outbox to the audit module (ADR-0004), as
/// <c>&lt;module&gt;.audit-recorded.v1</c> (<see cref="MessageTypeOf"/>). Keys and typed values only, never translated
/// text. Not sealed: each module publishes its own derived type.</summary>
public record AuditRecordedIntegrationEvent : IIntegrationEvent
{
    private readonly string? _category;

    /// <summary>The message type after the module name.</summary>
    public const string MessageTypeSuffix = "audit-recorded.v1";

    /// <summary>The record ID: the audit module's idempotency key.</summary>
    public required Guid RecordId { get; init; }

    /// <summary>The audit scope (business action) the change belongs to.</summary>
    public required Guid ScopeId { get; init; }

    /// <summary>
    /// The parent of that scope (caller, or the scope that published the message the change handled).
    /// </summary>
    public Guid? ParentScopeId { get; init; }

    /// <summary>
    /// The scope's key (<c>audit.accounts.opened</c>); <c>audit.unscoped</c> for changes outside a scope.
    /// </summary>
    public required string ScopeKey { get; init; }

    /// <summary>The scope's typed parameters.</summary>
    public IReadOnlyDictionary<string, AuditWireValue> ScopeParameters { get; init; } =
        new Dictionary<string, AuditWireValue>();

    /// <summary>The category of the scope: <c>change</c>, <c>read</c>, <c>security</c> or <c>custom</c>. A message from
    /// before the categories is a read or a change.</summary>
    public string Category
    {
        get => _category ?? (Action == "read" ? "read" : "change");
        init => _category = value;
    }

    /// <summary>The OpenTelemetry trace ID (32 hex characters), if any.</summary>
    public string? TraceId { get; init; }

    /// <summary>The user ID; <see langword="null"/> for system work. Never a name.</summary>
    public string? UserId { get; init; }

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

    /// <summary>When the change was saved (UTC from <see cref="TimeProvider"/>).</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>The module that owns the entity (<c>banking</c>).</summary>
    public required string Module { get; init; }

    /// <summary>The audited entity type key (<c>account</c>); <see langword="null"/> for an event that is not about one
    /// entity.</summary>
    public string? EntityType { get; init; }

    /// <summary>The entity ID as invariant text.</summary>
    public string? EntityId { get; init; }

    /// <summary><c>created</c>, <c>changed</c>, <c>deleted</c>, <c>read</c> or <c>recorded</c>.</summary>
    public required string Action { get; init; }

    /// <summary>The domain event's meaning as a key, if any.</summary>
    public string? EventKey { get; init; }

    /// <summary>The field changes; empty below <see cref="AuditLevel.Full"/>.</summary>
    public IReadOnlyList<AuditWireFieldChange> Changes { get; init; } = [];

    /// <summary>App-specific data the framework has no field for (<c>aiModel</c>), from
    /// <c>IAuditScope.Extend</c>.</summary>
    public IReadOnlyDictionary<string, AuditWireValue> Extensions { get; init; } =
        new Dictionary<string, AuditWireValue>();

    /// <summary>The message type a module publishes its audit records under.</summary>
    /// <param name="module">The module name (<c>banking</c>).</param>
    /// <returns><c>banking.audit-recorded.v1</c>.</returns>
    public static string MessageTypeOf(string module)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        return $"{module}.{MessageTypeSuffix}";
    }

    /// <summary>The message for <paramref name="record"/>.</summary>
    /// <param name="record">The record.</param>
    /// <returns>The message.</returns>
    public static AuditRecordedIntegrationEvent From(AuditRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new AuditRecordedIntegrationEvent
        {
            RecordId = record.Id,
            ScopeId = record.ScopeId.Value,
            ParentScopeId = record.ParentScopeId?.Value,
            ScopeKey = record.ScopeKey,
            ScopeParameters = AuditWireValue.From(record.ScopeParameters),
            Category = CategoryName(record.Category),
            TraceId = record.TraceId,
            UserId = record.UserId,
            TenantId = record.TenantId,
            Application = record.Application,
            Channel = record.Channel,
            UnitId = record.UnitId,
            ActingForUserId = record.ActingForUserId,
            SessionId = record.SessionId,
            OccurredAt = record.OccurredAt,
            Module = record.ModuleName,
            EntityType = record.EntityType,
            EntityId = record.EntityId,
            Action = ActionName(record.Action),
            EventKey = record.EventKey,
            Changes = [.. record.Changes.Select(AuditWireFieldChange.From)],
            Extensions = AuditWireValue.From(record.Extensions),
        };
    }

    /// <summary>The record back, as the audit module stores it.</summary>
    /// <returns>The record.</returns>
    /// <exception cref="FormatException">An unknown action or value kind.</exception>
    public AuditRecord ToAuditRecord() => new()
    {
        Id = RecordId,
        ScopeId = new AuditScopeId(ScopeId),
        ParentScopeId = ParentScopeId is { } parent ? new AuditScopeId(parent) : null,
        ScopeKey = ScopeKey,
        ScopeParameters = AuditWireValue.ToAuditValues(ScopeParameters),
        Category = Category switch
        {
            "change" => AuditCategory.Change,
            "read" => AuditCategory.Read,
            "security" => AuditCategory.Security,
            "custom" => AuditCategory.Custom,
            _ => throw new FormatException($"'{Category}' is not an audit category."),
        },
        TraceId = TraceId,
        UserId = UserId,
        TenantId = TenantId,
        Application = Application,
        Channel = Channel,
        UnitId = UnitId,
        ActingForUserId = ActingForUserId,
        SessionId = SessionId,
        OccurredAt = OccurredAt,
        ModuleName = Module,
        EntityType = EntityType,
        EntityId = EntityId,
        Action = Action switch
        {
            "created" => AuditAction.Created,
            "changed" => AuditAction.Changed,
            "deleted" => AuditAction.Deleted,
            "read" => AuditAction.Read,
            "recorded" => AuditAction.Recorded,
            _ => throw new FormatException($"'{Action}' is not an audit action."),
        },
        EventKey = EventKey,
        Changes = [.. Changes.Select(change => change.ToAuditFieldChange())],
        Extensions = AuditWireValue.ToAuditValues(Extensions),
    };

    private static string CategoryName(AuditCategory category) => category switch
    {
        AuditCategory.Change => "change",
        AuditCategory.Read => "read",
        AuditCategory.Security => "security",
        AuditCategory.Custom => "custom",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown audit category."),
    };

    private static string ActionName(AuditAction action) => action switch
    {
        AuditAction.Created => "created",
        AuditAction.Changed => "changed",
        AuditAction.Deleted => "deleted",
        AuditAction.Read => "read",
        AuditAction.Recorded => "recorded",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown audit action."),
    };
}
