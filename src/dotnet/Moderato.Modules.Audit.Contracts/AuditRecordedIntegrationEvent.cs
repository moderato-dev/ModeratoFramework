using System.Diagnostics.CodeAnalysis;
using Moderato.Auditing.Abstractions;
using Moderato.Contracts;

namespace Moderato.EntityFrameworkCore.Auditing;

/// <summary>
/// One <see cref="AuditRecord"/> on its way from a module's outbox to the central audit module (ADR-0004). Message type
/// <c>&lt;module&gt;.audit-recorded.v1</c> (<see cref="MessageTypeOf"/>), one message per record, partition key
/// <c>&lt;entityType&gt;:&lt;entityId&gt;</c>. The audit module subscribes per audited module with this type and stores the
/// record idempotently on <see cref="RecordId"/>. Keys and typed values only, never translated text.
/// </summary>
public record AuditRecordedIntegrationEvent : IIntegrationEvent
{
    /// <summary>The message type after the module name.</summary>
    public const string MessageTypeSuffix = "audit-recorded.v1";

    /// <summary>The record ID: the audit module's idempotency key.</summary>
    public required Guid RecordId { get; init; }

    /// <summary>The audit scope (business action) the change belongs to.</summary>
    public required Guid ScopeId { get; init; }

    /// <summary>The parent of that scope (caller, or the scope that published the message the change handled).</summary>
    public Guid? ParentScopeId { get; init; }

    /// <summary>The scope's key (<c>audit.accounts.opened</c>); <c>audit.unscoped</c> for changes outside a scope.</summary>
    public required string ScopeKey { get; init; }

    /// <summary>The scope's typed parameters.</summary>
    public IReadOnlyDictionary<string, AuditWireValue> ScopeParameters { get; init; } = new Dictionary<string, AuditWireValue>();

    /// <summary>The OpenTelemetry trace ID (32 hex characters), if any.</summary>
    public string? TraceId { get; init; }

    /// <summary>The user ID; <see langword="null"/> for system work. Never a name.</summary>
    public string? UserId { get; init; }

    /// <summary>The tenant ID; <see langword="null"/> in host scope or without multi-tenancy.</summary>
    public string? TenantId { get; init; }

    /// <summary>When the change was saved (UTC from <see cref="TimeProvider"/>).</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>The module that owns the entity (<c>banking</c>).</summary>
    public required string Module { get; init; }

    /// <summary>The audited entity type key (<c>account</c>).</summary>
    public required string EntityType { get; init; }

    /// <summary>The entity ID as invariant text.</summary>
    public required string EntityId { get; init; }

    /// <summary><c>created</c>, <c>changed</c>, <c>deleted</c> or <c>read</c>.</summary>
    public required string Action { get; init; }

    /// <summary>The domain event's meaning as a key, if any.</summary>
    public string? EventKey { get; init; }

    /// <summary>The field changes; empty below <see cref="AuditLevel.Full"/>.</summary>
    public IReadOnlyList<AuditWireFieldChange> Changes { get; init; } = [];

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
            ScopeParameters = record.ScopeParameters.ToDictionary(p => p.Key, p => AuditWireValue.From(p.Value), StringComparer.Ordinal),
            TraceId = record.TraceId,
            UserId = record.UserId,
            TenantId = record.TenantId,
            OccurredAt = record.OccurredAt,
            Module = record.ModuleName,
            EntityType = record.EntityType,
            EntityId = record.EntityId,
            Action = ActionName(record.Action),
            EventKey = record.EventKey,
            Changes = [.. record.Changes.Select(AuditWireFieldChange.From)],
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
        ScopeParameters = ScopeParameters.ToDictionary(p => p.Key, p => p.Value.ToAuditValue(), StringComparer.Ordinal),
        TraceId = TraceId,
        UserId = UserId,
        TenantId = TenantId,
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
            _ => throw new FormatException($"'{Action}' is not an audit action."),
        },
        EventKey = EventKey,
        Changes = [.. Changes.Select(change => change.ToAuditFieldChange())],
    };

    private static string ActionName(AuditAction action) => action switch
    {
        AuditAction.Created => "created",
        AuditAction.Changed => "changed",
        AuditAction.Deleted => "deleted",
        AuditAction.Read => "read",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown audit action."),
    };
}

/// <summary>
/// The CLR type one module publishes its audit records as: the messaging registry allows one publisher per event type, so each
/// module's DbContext makes its own. Same JSON as <see cref="AuditRecordedIntegrationEvent"/>, which subscribers use.
/// </summary>
/// <typeparam name="TDbContext">The publishing module's DbContext.</typeparam>
internal sealed record ModuleAuditRecorded<TDbContext> : AuditRecordedIntegrationEvent
{
    [SetsRequiredMembers]
    public ModuleAuditRecorded(AuditRecordedIntegrationEvent payload)
        : base(payload)
    {
    }
}
