namespace Moderato.Modules.Audit.Infrastructure;

/// <summary>
/// One stored audit record: the wire record, with the scope parameters and field changes as JSON (wire form).
/// </summary>
internal sealed class AuditRecordRow
{
    public long Sequence { get; set; }

    public Guid RecordId { get; set; }

    public string? TenantId { get; set; }

    public Guid ScopeId { get; set; }

    public Guid? ParentScopeId { get; set; }

    public required string ScopeKey { get; set; }

    public required string ScopeParameters { get; set; }

    public string? TraceId { get; set; }

    public string? UserId { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public required string Module { get; set; }

    public required string EntityType { get; set; }

    public required string EntityId { get; set; }

    public required string Action { get; set; }

    public string? EventKey { get; set; }

    public required string Changes { get; set; }
}
